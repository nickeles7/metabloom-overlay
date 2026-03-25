using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Orchestrates the re-analysis process when user requests deeper consideration
    /// </summary>
    public class ReAnalysisOrchestrator : IReAnalysisService, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly IAiService _aiService;
        private readonly IPromptService _promptService;
        private readonly IResponseComparisonLogger _responseLogger;
        private readonly ILogger<ReAnalysisOrchestrator> _logger;
        private readonly List<IDisposable> _subscriptions = new();
        private CancellationTokenSource _cancellationTokenSource;

        public ReAnalysisOrchestrator(
            IEventBus eventBus,
            IAiService aiService,
            IPromptService promptService,
            IResponseComparisonLogger responseLogger,
            ILogger<ReAnalysisOrchestrator> logger)
        {
            _eventBus = eventBus;
            _aiService = aiService;
            _promptService = promptService;
            _responseLogger = responseLogger;
            _logger = logger;
            
            SubscribeToEvents();
        }

        private void SubscribeToEvents()
        {
            // Subscribe to re-analysis requests
            _subscriptions.Add(
                _eventBus.Subscribe<ReAnalysisRequestedEvent>(async evt =>
                {
                    await HandleReAnalysisRequest(evt);
                })
            );
            
            // Cancel re-analysis if user picks a card
            _subscriptions.Add(
                _eventBus.Subscribe<UserPickedCardEvent>(evt =>
                {
                    CancelReAnalysis();
                })
            );
        }

        private async Task HandleReAnalysisRequest(ReAnalysisRequestedEvent evt)
        {
            try
            {
                _logger.LogInformation("Starting re-analysis for pick #{PickNumber}", 
                    evt.Context.OriginalPayload?.PickNumber ?? 0);
                
                await PerformReAnalysisAsync(evt.Context);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling re-analysis request");
            }
        }

        public async Task PerformReAnalysisAsync(ReAnalysisContext context)
        {
            if (context?.OriginalPayload == null)
            {
                _logger.LogError("Cannot perform re-analysis - invalid context");
                return;
            }
            
            // Cancel any existing re-analysis
            _cancellationTokenSource?.Cancel();
            _cancellationTokenSource = new CancellationTokenSource();
            var cancellationToken = _cancellationTokenSource.Token;
            
            var stopwatch = Stopwatch.StartNew();
            
            try
            {
                _logger.LogInformation("Beginning re-analysis for {Cards}", 
                    string.Join(", ", context.OriginalPayload.CardNames));
                
                // Build the re-analysis prompt with the previous response as context
                var systemPrompt = await BuildReAnalysisPrompt(context);
                
                if (string.IsNullOrEmpty(systemPrompt))
                {
                    _logger.LogError("Failed to build re-analysis prompt");
                    return;
                }
                
                // Create the enhanced payload with the same data as original
                var enhancedPayload = context.OriginalPayload;
                
                // Add the previous response to the context
                if (enhancedPayload.Metadata == null)
                {
                    enhancedPayload.Metadata = new Dictionary<string, object>();
                }
                enhancedPayload.Metadata["PreviousResponse"] = context.OriginalResponse;
                enhancedPayload.Metadata["PreviousRecommendation"] = context.OriginalRecommendation;
                enhancedPayload.Metadata["IsReAnalysis"] = true;
                
                _logger.LogDebug("Calling AI service for re-analysis");
                
                // Stream the re-analysis response and publish events (following DraftOrchestrator pattern)
                var fullResponse = new System.Text.StringBuilder();
                
                await foreach (var chunk in _aiService.GetRecommendationStreamAsync(enhancedPayload, cancellationToken))
                {
                    if (cancellationToken.IsCancellationRequested)
                        break;
                    
                    // Publish each chunk as an event (matching DraftOrchestrator.CallClaudeAsync pattern)
                    fullResponse.Append(chunk);
                    _eventBus.Publish(new AiResponseChunkEvent(chunk, isComplete: false));
                }
                
                // Log the complete re-analysis response
                _logger.LogInformation("Re-analysis response: {Response}", fullResponse.ToString());
                
                // Extract the new recommendation from the response
                var newRecommendation = ExtractRecommendationFromResponse(fullResponse.ToString());
                
                // Log to comparison logger
                _responseLogger.LogReAnalysisResponse(
                    context.OriginalPayload.PickNumber,
                    context.OriginalPayload.DeckClass,
                    context.OriginalPayload.CardNames.ToArray(),
                    context.OriginalRecommendation,
                    newRecommendation,
                    fullResponse.ToString()
                );
                
                // Signal completion (matching DraftOrchestrator pattern)
                _eventBus.Publish(new AiResponseChunkEvent("", isComplete: true));
                
                stopwatch.Stop();
                
                _logger.LogInformation("Re-analysis completed in {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
                
                // Publish completion event
                _eventBus.Publish(new ReAnalysisCompleteEvent(
                    "", // Response is handled through AiResponseChunkEvent
                    DetermineNewRecommendedIndex(context)
                )
                {
                    Duration = stopwatch.Elapsed,
                    RecommendationChanged = false // Will be determined by comparing responses
                });
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Re-analysis cancelled");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during re-analysis");
                throw;
            }
        }

        private async Task<string> BuildReAnalysisPrompt(ReAnalysisContext context)
        {
            try
            {
                // Get the hero class from the payload
                var heroClass = context.OriginalPayload.DeckClass?.ToUpper() ?? "MAGE";
                
                // Load the re-analysis prompt template using the correct method
                var template = await _promptService.GetSystemPromptAsync(heroClass, "reanalysis");
                
                if (string.IsNullOrEmpty(template))
                {
                    _logger.LogWarning("No re-analysis template found for {HeroClass}, using default", heroClass);
                    // Fall back to a basic re-analysis prompt
                    template = BuildDefaultReAnalysisPrompt();
                }
                
                // Replace placeholders with actual context
                template = template.Replace("{previous_response}", context.OriginalResponse ?? "No previous response");
                template = template.Replace("{previous_recommendation}", context.OriginalRecommendation ?? "Unknown");
                template = template.Replace("{X}", context.OriginalPayload.CurrentDeck?.Count.ToString() ?? "0");
                
                return template;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building re-analysis prompt");
                return BuildDefaultReAnalysisPrompt();
            }
        }

        private string BuildDefaultReAnalysisPrompt()
        {
            return @"<role>
You are reconsidering your Hearthstone Arena pick recommendation with deeper analysis.
</role>

<context>
You previously recommended a card. Now take more time to think through the decision.
</context>

<instruction>
Reconsider the three card options with more deliberate, step-by-step analysis.
You may confirm your original choice or change it based on deeper consideration.
</instruction>

<output>
Provide your final recommendation with refined reasoning in 40 words or less.
Use 🔄 emoji and indicate (Reinforced) or (Reconsidered) after the card name.
</output>";
        }

        private string ExtractRecommendationFromResponse(string response)
        {
            // Try to extract the card name from the response
            // Looking for pattern: **CardName** or just the first bold text
            var match = System.Text.RegularExpressions.Regex.Match(response, @"\*\*([^*]+)\*\*");
            if (match.Success)
            {
                var recommendation = match.Groups[1].Value;
                // Remove any indicators like (Reinforced) or (Reconsidered)
                recommendation = System.Text.RegularExpressions.Regex.Replace(recommendation, @"\s*\((?:Reinforced|Reconsidered)\)\s*", "");
                return recommendation.Trim();
            }
            
            // Fallback: try to find any card name from the original cards
            return "Unknown";
        }
        
        private int DetermineNewRecommendedIndex(ReAnalysisContext context)
        {
            // This would need to parse the response to determine which card was recommended
            // For now, return the original index
            return context.OriginalRecommendedIndex;
        }

        public void CancelReAnalysis()
        {
            _cancellationTokenSource?.Cancel();
            _logger.LogDebug("Re-analysis cancelled");
        }

        public void Dispose()
        {
            CancelReAnalysis();
            
            foreach (var subscription in _subscriptions)
            {
                subscription?.Dispose();
            }
            _subscriptions.Clear();
            
            _cancellationTokenSource?.Dispose();
        }
    }
}