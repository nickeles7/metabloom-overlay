using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Cloud-based scoring engine that communicates with AWS Lambda
    /// </summary>
    public class CloudScoreEngine : IScoreEngine
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<CloudScoreEngine> _logger;
        private readonly IConfiguration _configuration;
        private readonly string _lambdaEndpoint;
        private readonly int _timeoutMs;
        private readonly bool _enableDetailedLogging;

        public CloudScoreEngine(
            HttpClient httpClient,
            ILogger<CloudScoreEngine> logger,
            IConfiguration configuration)
        {
            _httpClient = httpClient;
            _logger = logger;
            _configuration = configuration;
            
            // Load configuration
            _lambdaEndpoint = _configuration["CloudScoring:Endpoint"] 
                ?? throw new InvalidOperationException("CloudScoring:Endpoint not configured in appsettings.json");
            _timeoutMs = int.Parse(_configuration["CloudScoring:TimeoutMs"] ?? "5000");
            _enableDetailedLogging = bool.Parse(_configuration["CloudScoring:EnableDetailedLogging"] ?? "true");
            
            // Configure HttpClient
            _httpClient.Timeout = TimeSpan.FromMilliseconds(_timeoutMs);
            
            _logger.LogInformation($"CloudScoreEngine initialized with endpoint: {_lambdaEndpoint}");
        }

        public async Task<ScoreResult> CalculateScoresAsync(List<string> cardOptions, DraftContext context)
        {
            var startTime = DateTime.UtcNow;
            
            try
            {
                _logger.LogInformation($"CloudScoreEngine: Calculating scores for {cardOptions.Count} cards, " +
                    $"Hero: {context.HeroClass}, Pick: {context.PickNumber}");

                // Build request payload matching Lambda expected format
                var request = new
                {
                    cards = cardOptions,
                    hero_class = context.HeroClass?.ToUpper() ?? "MAGE",
                    pick_number = context.PickNumber,
                    current_deck = context.CurrentDeck ?? new List<string>(),
                    mana_curve = ConvertManaCurveToDictionary(context.ManaCurve)
                };

                var jsonContent = JsonConvert.SerializeObject(request);
                
                if (_enableDetailedLogging)
                {
                    _logger.LogDebug($"CloudScoreEngine Request: {jsonContent}");
                }

                var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                // Send request to Lambda
                var response = await _httpClient.PostAsync(_lambdaEndpoint, httpContent);
                
                // Read response
                var responseContent = await response.Content.ReadAsStringAsync();
                
                if (_enableDetailedLogging)
                {
                    _logger.LogDebug($"CloudScoreEngine Response Status: {response.StatusCode}");
                    _logger.LogDebug($"CloudScoreEngine Response: {responseContent}");
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError($"CloudScoreEngine failed with status {response.StatusCode}: {responseContent}");
                    throw new HttpRequestException($"Lambda returned {response.StatusCode}: {responseContent}");
                }

                // Parse Lambda response
                var lambdaResponse = JsonConvert.DeserializeObject<LambdaScoreResponse>(responseContent);
                
                if (lambdaResponse == null || !lambdaResponse.Success)
                {
                    var error = lambdaResponse?.Error ?? "Unknown error";
                    _logger.LogError($"CloudScoreEngine Lambda processing failed: {error}");
                    throw new InvalidOperationException($"Lambda processing failed: {error}");
                }

                // Convert to ScoreResult - properly converting JObject to Dictionary
                var result = new ScoreResult
                {
                    Scores = lambdaResponse.Scores ?? new Dictionary<string, double>(),
                    RecommendedCard = lambdaResponse.RecommendedCard,
                    RecommendedIndex = lambdaResponse.RecommendedIndex,
                    EnhancedCards = ConvertJObjectsToList(lambdaResponse.EnhancedCards),
                    DeckMetadata = ConvertJObjectsToList(lambdaResponse.DeckMetadata),
                    DeckAnalysis = lambdaResponse.DeckAnalysis,
                    PickPhase = DeterminePickPhase(context.PickNumber),
                    EngineVersion = "CloudScoreEngine-1.0",
                    CalculationTimeMs = (long)(DateTime.UtcNow - startTime).TotalMilliseconds
                };

                _logger.LogInformation($"CloudScoreEngine completed in {result.CalculationTimeMs}ms. " +
                    $"Recommended: {result.RecommendedCard} (index {result.RecommendedIndex})");

                // Log scores for debugging
                foreach (var score in result.Scores)
                {
                    _logger.LogDebug($"  {score.Key}: {score.Value:F1}");
                }

                return result;
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError(ex, $"CloudScoreEngine timeout after {_timeoutMs}ms");
                throw new TimeoutException($"Lambda request timed out after {_timeoutMs}ms", ex);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "CloudScoreEngine network error");
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CloudScoreEngine unexpected error");
                throw;
            }
        }

        private List<object> ConvertJObjectsToList(List<JObject> jobjects)
        {
            if (jobjects == null) return new List<object>();
            
            var result = new List<object>();
            foreach (var jobj in jobjects)
            {
                var dict = new Dictionary<string, object>();
                foreach (var prop in jobj.Properties())
                {
                    // Special handling for coverage arrays
                    if (prop.Name == "coverage" && prop.Value is JArray jarray)
                    {
                        // Convert JArray to List<string>
                        dict[prop.Name] = jarray.Select(t => t.ToString()).ToList();
                    }
                    else if (prop.Value is JArray otherArray)
                    {
                        // Handle any other arrays
                        dict[prop.Name] = otherArray.Select(t => t.ToString()).ToList();
                    }
                    else
                    {
                        // Normal properties
                        dict[prop.Name] = prop.Value.ToObject<object>();
                    }
                }
                result.Add(dict);
            }
            return result;
        }
        
        private Dictionary<string, int> ConvertManaCurveToDictionary(Dictionary<int, int> manaCurve)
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

        private string DeterminePickPhase(int pickNumber)
        {
            if (pickNumber <= 10)
                return "foundation";
            else if (pickNumber <= 20)
                return "refinement";
            else
                return "completion";
        }

        /// <summary>
        /// Response model from Lambda function
        /// </summary>
        private class LambdaScoreResponse
        {
            [JsonProperty("success")]
            public bool Success { get; set; }

            [JsonProperty("scores")]
            public Dictionary<string, double> Scores { get; set; }

            [JsonProperty("recommended_card")]
            public string RecommendedCard { get; set; }

            [JsonProperty("recommended_index")]
            public int RecommendedIndex { get; set; }

            [JsonProperty("enhanced_cards")]
            public List<JObject> EnhancedCards { get; set; }
            
            [JsonProperty("deck_metadata")]  
            public List<JObject> DeckMetadata { get; set; }

            [JsonProperty("deck_analysis")]
            public Dictionary<string, object> DeckAnalysis { get; set; }

            [JsonProperty("engine_version")]
            public string EngineVersion { get; set; }

            [JsonProperty("processing_time_ms")]
            public long ProcessingTimeMs { get; set; }

            [JsonProperty("error")]
            public string Error { get; set; }
        }
    }
}