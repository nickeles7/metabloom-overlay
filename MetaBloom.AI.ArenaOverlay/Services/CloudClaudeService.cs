using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Cloud-based Claude AI service that communicates with AWS Lambda
    /// Replaces AnthropicService for cloud-only architecture
    /// </summary>
    public class CloudClaudeService : IAiService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<CloudClaudeService> _logger;
        private readonly IEventBus _eventBus;
        private readonly string _lambdaEndpoint;
        private readonly int _timeoutMs;
        private readonly bool _enableDetailedLogging;
        private readonly SemaphoreSlim _apiSemaphore = new SemaphoreSlim(1, 1);
        private CancellationTokenSource _currentRequestCts;

        public CloudClaudeService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<CloudClaudeService> logger,
            IEventBus eventBus)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
            _eventBus = eventBus;

            // Load configuration
            _lambdaEndpoint = _configuration["CloudClaude:Endpoint"]
                ?? throw new InvalidOperationException("CloudClaude:Endpoint not configured in appsettings.json");
            _timeoutMs = int.Parse(_configuration["CloudClaude:TimeoutMs"] ?? "30000");
            _enableDetailedLogging = bool.Parse(_configuration["CloudClaude:EnableDetailedLogging"] ?? "true");

            // Configure HttpClient
            _httpClient.Timeout = TimeSpan.FromMilliseconds(_timeoutMs);

            _logger.LogInformation($"CloudClaudeService initialized with endpoint: {_lambdaEndpoint}");
        }

        public async Task<string> GetCardRecommendationAsync(CardPayload payload, CancellationToken ct = default)
        {
            // For cloud service, we don't stream - just get the complete response
            var response = await GetRecommendationFromLambda(payload, ct);
            return response;
        }

        public async IAsyncEnumerable<string> GetRecommendationStreamAsync(
            CardPayload payload,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            // Since Lambda returns complete response, we simulate streaming for compatibility
            // This maintains the interface while using cloud service
            
            _logger.LogInformation("CloudClaudeService: Starting recommendation request");
            
            // Cancel any existing request
            _currentRequestCts?.Cancel();
            _currentRequestCts?.Dispose();
            _currentRequestCts = new CancellationTokenSource();
            
            // Link the cancellation tokens
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _currentRequestCts.Token);
            
            // Wait for semaphore
            try
            {
                await _apiSemaphore.WaitAsync(linkedCts.Token);
                _logger.LogDebug("API semaphore acquired");
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("API call cancelled while waiting for semaphore");
                yield break;
            }

            try
            {
                // Get the complete response from Lambda
                var response = await GetRecommendationFromLambda(payload, linkedCts.Token);
                
                // Simulate streaming by yielding the complete response at once
                // This maintains compatibility with the existing event system
                if (!string.IsNullOrEmpty(response))
                {
                    // Yield chunks to simulate streaming (for UI compatibility)
                    // But since UI buffers everything anyway, we can just send it all
                    yield return response;
                }
            }
            finally
            {
                _apiSemaphore.Release();
                _logger.LogDebug("API semaphore released");
            }
        }

        private async Task<string> GetRecommendationFromLambda(CardPayload payload, CancellationToken ct)
        {
            var startTime = DateTime.UtcNow;
            
            try
            {
                _logger.LogInformation($"CloudClaudeService: Getting recommendation for {payload.CardNames.Count} cards, " +
                    $"Hero: {payload.DeckClass}, Pick: {payload.PickNumber}");

                // Build request for Lambda
                var request = BuildLambdaRequest(payload);
                
                var jsonContent = JsonConvert.SerializeObject(request);
                
                if (_enableDetailedLogging)
                {
                    _logger.LogDebug($"CloudClaudeService Request: {jsonContent}");
                }

                var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                // Send request to Lambda
                var response = await _httpClient.PostAsync(_lambdaEndpoint, httpContent, ct);
                
                // Read response
                var responseContent = await response.Content.ReadAsStringAsync();
                
                if (_enableDetailedLogging)
                {
                    _logger.LogDebug($"CloudClaudeService Response Status: {response.StatusCode}");
                    _logger.LogDebug($"CloudClaudeService Response: {responseContent}");
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError($"CloudClaudeService failed with status {response.StatusCode}: {responseContent}");
                    
                    // Handle rate limiting specifically
                    if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable)
                    {
                        return "[Rate limited - Too many requests. Please wait a moment and try again.]";
                    }
                    
                    return $"[Error: Cloud service returned {response.StatusCode}. Please try again.]";
                }

                // Parse Lambda response
                var lambdaResponse = JsonConvert.DeserializeObject<LambdaClaudeResponse>(responseContent);
                
                if (lambdaResponse == null || !lambdaResponse.Success)
                {
                    var error = lambdaResponse?.Error ?? "Unknown error";
                    _logger.LogError($"CloudClaudeService Lambda processing failed: {error}");
                    return $"[Error: {error}]";
                }

                var processingTime = (DateTime.UtcNow - startTime).TotalMilliseconds;
                _logger.LogInformation($"CloudClaudeService completed in {processingTime:F0}ms. " +
                    $"Response length: {lambdaResponse.Response?.Length ?? 0} chars");

                return lambdaResponse.Response ?? "[No response from AI]";
            }
            catch (TaskCanceledException)
            {
                _logger.LogWarning("CloudClaudeService request cancelled or timed out");
                return "[Error: Request timed out. The cloud service might be slow or unavailable.]";
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "CloudClaudeService network error");
                return "[Error: Network connection failed. Check your internet connection.]";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CloudClaudeService unexpected error");
                return $"[Error: {ex.Message}]";
            }
        }

        private object BuildLambdaRequest(CardPayload payload)
        {
            // Determine if this is a re-analysis request
            bool isReAnalysis = false;
            string previousResponse = null;
            string previousRecommendation = null;
            
            if (payload is EnhancedCardPayload enhanced && enhanced.Metadata != null)
            {
                if (enhanced.Metadata.TryGetValue("IsReAnalysis", out var reAnalysisFlag) && 
                    reAnalysisFlag is bool flag && flag)
                {
                    isReAnalysis = true;
                    
                    if (enhanced.Metadata.TryGetValue("PreviousResponse", out var prevResp))
                    {
                        previousResponse = prevResp?.ToString();
                    }
                    if (enhanced.Metadata.TryGetValue("PreviousRecommendation", out var prevRec))
                    {
                        previousRecommendation = prevRec?.ToString();
                    }
                }
            }

            // Build the request object
            var request = new Dictionary<string, object>
            {
                ["hero_class"] = payload.DeckClass?.ToUpper() ?? "MAGE",
                ["pick_number"] = payload.PickNumber,
                ["pick_phase"] = DeterminePickPhase(payload),
                ["is_reanalysis"] = isReAnalysis
            };

            // Add enhanced card data if available
            if (payload is EnhancedCardPayload enhancedPayload)
            {
                request["enhanced_cards"] = enhancedPayload.EnhancedCards ?? new List<object>();
                request["recommended_card"] = enhancedPayload.RecommendedCard ?? "";
                request["score_difference"] = GetScoreDifference(enhancedPayload.Scores);
                request["deck_analysis"] = enhancedPayload.DeckAnalysis ?? new Dictionary<string, object>();
                
                // Add information matrices for structured reasoning
                if (enhancedPayload.InformationMatrices != null && enhancedPayload.InformationMatrices.Count > 0)
                {
                    request["information_matrices"] = enhancedPayload.InformationMatrices;
                    _logger.LogInformation("Including {Count} information matrices in Claude request", 
                        enhancedPayload.InformationMatrices.Count);
                }
                
                // Add re-analysis context if applicable
                if (isReAnalysis)
                {
                    request["previous_response"] = previousResponse ?? "";
                    request["previous_recommendation"] = previousRecommendation ?? "";
                }
            }
            else
            {
                // Basic payload - just card names
                request["enhanced_cards"] = payload.CardNames.Select(name => new
                {
                    name = name,
                    mana_cost = -1,
                    card_type = "Unknown"
                }).ToList();
            }

            // Add deck context
            request["current_deck"] = payload.CurrentDeck ?? new List<string>();
            request["mana_curve"] = ConvertManaCurve(payload.ManaCurve);

            return request;
        }

        private string DeterminePickPhase(CardPayload payload)
        {
            // Check if phase is provided in enhanced payload
            if (payload is EnhancedCardPayload enhanced && !string.IsNullOrEmpty(enhanced.PickPhase))
            {
                return enhanced.PickPhase;
            }

            // Otherwise determine from pick number
            return payload.PickNumber switch
            {
                1 => "legendary_choice",
                >= 2 and <= 10 => "foundation",
                >= 11 and <= 20 => "refinement",
                >= 21 and <= 30 => "completion",
                >= 31 and <= 35 => "redraft",
                _ => "unknown"
            };
        }

        private double GetScoreDifference(Dictionary<string, double> scores)
        {
            if (scores == null || scores.Count < 2) return 0;
            
            var sorted = scores.Values.OrderByDescending(s => s).ToList();
            return sorted[0] - sorted[1];
        }

        private Dictionary<string, int> ConvertManaCurve(Dictionary<int, int> manaCurve)
        {
            if (manaCurve == null || manaCurve.Count == 0)
            {
                // Return default empty mana curve
                return Enumerable.Range(0, 8)
                    .ToDictionary(i => i.ToString(), i => 0);
            }

            // Convert int keys to string keys for JSON
            return manaCurve.ToDictionary(
                kvp => kvp.Key.ToString(),
                kvp => kvp.Value
            );
        }

        public async Task<ChatResponse> SendChatMessageAsync(ChatRequest request, CancellationToken ct = default)
        {
            try
            {
                _logger.LogInformation($"Sending chat message to Lambda");
                
                // Build the deck_context with ALL required fields
                var deckContext = new Dictionary<string, object>
                {
                    ["hero_class"] = request.DeckContext?.DeckClass ?? "Unknown",
                    ["pick_number"] = request.DeckContext?.PickNumber ?? 0,
                    ["draft_phase"] = DeterminePickPhase(request.DeckContext),
                    ["current_deck"] = request.DeckContext?.CurrentDeck ?? new List<string>()
                };
                
                // CRITICAL: Add current_options from the request
                if (request.CurrentOptions != null && request.CurrentOptions.Count > 0)
                {
                    deckContext["current_options"] = request.CurrentOptions;
                    _logger.LogInformation("Including current options: [{Options}]", 
                        string.Join(", ", request.CurrentOptions));
                }
                else if (request.DeckContext?.CardNames != null && request.DeckContext.CardNames.Count > 0)
                {
                    // Fallback to CardNames if CurrentOptions not provided
                    deckContext["current_options"] = request.DeckContext.CardNames;
                    _logger.LogInformation("Using CardNames as current options: [{Options}]", 
                        string.Join(", ", request.DeckContext.CardNames));
                }
                else
                {
                    _logger.LogWarning("No current options available in chat request!");
                    deckContext["current_options"] = new List<string>();
                }
                
                // Add enhanced_cards if available (with abbreviated field names)
                if (request.EnhancedCards != null && request.EnhancedCards.Count > 0)
                {
                    deckContext["enhanced_cards"] = request.EnhancedCards;
                    _logger.LogInformation("Including {Count} enhanced cards with scores", 
                        request.EnhancedCards.Count);
                }
                else
                {
                    deckContext["enhanced_cards"] = new List<object>();
                }
                
                // Add pick_history if available (Level 1 - names only)
                if (request.PickHistory != null && request.PickHistory.Count > 0)
                {
                    deckContext["pick_history"] = request.PickHistory;
                    _logger.LogInformation("Including {Count} picks in history", 
                        request.PickHistory.Count);
                }
                else
                {
                    deckContext["pick_history"] = new List<object>();
                }
                
                // Build the chat request for Lambda
                var lambdaRequest = new Dictionary<string, object>
                {
                    ["request_type"] = "chat",
                    ["message"] = request.Message,
                    ["conversation_history"] = request.ConversationHistory?.Select(m => new Dictionary<string, string>
                    {
                        ["role"] = m.Role,
                        ["content"] = m.Content
                    }).ToList() ?? new List<Dictionary<string, string>>(),
                    ["conversation_id"] = request.ConversationId ?? Guid.NewGuid().ToString(),
                    ["deck_context"] = deckContext
                };
                
                // Include information matrices if provided
                if (request.InformationMatrices != null && request.InformationMatrices.Count > 0)
                {
                    lambdaRequest["information_matrices"] = request.InformationMatrices;
                    _logger.LogInformation($"Including {request.InformationMatrices.Count} matrices in chat request");
                }
                
                var json = JsonConvert.SerializeObject(lambdaRequest);
                
                if (_enableDetailedLogging)
                {
                    _logger.LogDebug($"Chat request to Lambda: {json}");
                }
                
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync(_lambdaEndpoint, content, ct);
                
                var responseBody = await response.Content.ReadAsStringAsync();
                
                if (_enableDetailedLogging)
                {
                    _logger.LogDebug($"Lambda chat response: {responseBody}");
                }
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError($"Lambda returned error status: {response.StatusCode}");
                    return new ChatResponse
                    {
                        Success = false,
                        Error = $"Lambda error: {response.StatusCode}"
                    };
                }
                
                var lambdaResponse = JsonConvert.DeserializeObject<LambdaChatResponse>(responseBody);
                
                if (lambdaResponse.Success)
                {
                    _logger.LogInformation($"Chat response received from Lambda");
                    return new ChatResponse
                    {
                        Success = true,
                        Response = lambdaResponse.Response,
                        ConversationId = lambdaResponse.ConversationId ?? request.ConversationId
                    };
                }
                else
                {
                    _logger.LogError($"Lambda chat error: {lambdaResponse.Error}");
                    return new ChatResponse
                    {
                        Success = false,
                        Error = lambdaResponse.Error
                    };
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "HTTP error calling Lambda for chat");
                return new ChatResponse
                {
                    Success = false,
                    Error = $"Network error: {ex.Message}"
                };
            }
            catch (TaskCanceledException)
            {
                _logger.LogWarning("Lambda chat request timed out");
                return new ChatResponse
                {
                    Success = false,
                    Error = "Request timed out"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in chat request");
                return new ChatResponse
                {
                    Success = false,
                    Error = $"Error: {ex.Message}"
                };
            }
        }

        /// <summary>
        /// Response model from Lambda function
        /// </summary>
        private class LambdaClaudeResponse
        {
            [JsonProperty("success")]
            public bool Success { get; set; }

            [JsonProperty("response")]
            public string Response { get; set; }

            [JsonProperty("hero_class")]
            public string HeroClass { get; set; }

            [JsonProperty("pick_number")]
            public int PickNumber { get; set; }

            [JsonProperty("phase")]
            public string Phase { get; set; }

            [JsonProperty("is_reanalysis")]
            public bool IsReanalysis { get; set; }

            [JsonProperty("processing_time_ms")]
            public int ProcessingTimeMs { get; set; }

            [JsonProperty("model")]
            public string Model { get; set; }

            [JsonProperty("error")]
            public string Error { get; set; }

            [JsonProperty("error_type")]
            public string ErrorType { get; set; }

            [JsonProperty("usage")]
            public Dictionary<string, object> Usage { get; set; }
        }
        
        /// <summary>
        /// Chat response model from Lambda
        /// </summary>
        private class LambdaChatResponse
        {
            [JsonProperty("success")]
            public bool Success { get; set; }
            
            [JsonProperty("response")]
            public string Response { get; set; }
            
            [JsonProperty("conversation_id")]
            public string ConversationId { get; set; }
            
            [JsonProperty("error")]
            public string Error { get; set; }
            
            [JsonProperty("model")]
            public string Model { get; set; }
            
            [JsonProperty("usage")]
            public Dictionary<string, object> Usage { get; set; }
        }
    }
}