using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Orchestrates the draft process by subscribing to card detection events
    /// and coordinating score calculation and AI recommendations
    /// </summary>
    public class DraftOrchestrator : IDraftOrchestrator
    {
        private readonly IEventBus _eventBus;
        private readonly IScoreEngine _scoreEngine;
        private readonly IAiService _aiService;
        private readonly IResponseComparisonLogger _responseLogger;
        private readonly ICoverageService _coverageService;
        private readonly IMatrixBuilder _matrixBuilder;
        private readonly IMatrixCacheService _matrixCache;
        private readonly ILogger<DraftOrchestrator> _logger;
        private IDisposable _subscription;
        private DraftContext _currentContext;
        private CancellationTokenSource _currentAiCancellation;
        private System.Threading.Timer _debounceTimer;
        private CardPayload _pendingCardPayload;
        private ScoreResult _pendingScoreResult;
        private readonly TimeSpan _debounceDelay = TimeSpan.FromMilliseconds(1500); // Wait 1.5 seconds after last pick to avoid rate limits

        public DraftOrchestrator(
            IEventBus eventBus, 
            IScoreEngine scoreEngine,
            IAiService aiService,
            IResponseComparisonLogger responseLogger,
            ICoverageService coverageService,
            IMatrixBuilder matrixBuilder,
            IMatrixCacheService matrixCache,
            ILogger<DraftOrchestrator> logger)
        {
            _eventBus = eventBus;
            _scoreEngine = scoreEngine;
            _aiService = aiService;
            _responseLogger = responseLogger;
            _coverageService = coverageService;
            _matrixBuilder = matrixBuilder;
            _matrixCache = matrixCache;
            _logger = logger;
            
            // Initialize empty context
            _currentContext = new DraftContext();
            
            // Subscribe to card detection events
            _subscription = _eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected);
            _logger.LogInformation("DraftOrchestrator subscribed to CardsDetectedEvent");
            
            // Subscribe to user picked card events to track deck
            _eventBus.Subscribe<UserPickedCardEvent>(OnUserPickedCard);
            _logger.LogInformation("DraftOrchestrator subscribed to UserPickedCardEvent");
            
            _logger.LogInformation("DraftOrchestrator fully initialized with all subscriptions");
        }

        public DraftContext GetCurrentContext()
        {
            return _currentContext;
        }

        public void CancelCurrentProcessing()
        {
            _logger.LogInformation("Cancel requested for current processing");
            _currentAiCancellation?.Cancel();
        }

        public void ResetDraft()
        {
            _logger.LogInformation("Resetting draft context");
            _currentContext = new DraftContext();
        }

        public async Task ProcessTurnAsync(CardPayload cards)
        {
            _logger.LogInformation("=== ProcessTurnAsync START - Pick {PickNumber} ===", cards?.PickNumber ?? -1);
            
            try
            {
                if (cards == null)
                {
                    _logger.LogError("ProcessTurnAsync received null CardPayload!");
                    return;
                }
                
                _logger.LogInformation("Processing turn {PickNumber} for class {Class}, Deck has {DeckCount} cards", 
                    cards.PickNumber, cards.DeckClass, cards.CurrentDeck?.Count ?? 0);

                // Update context from the payload
                // Only update hero class if it's not empty (preserve existing value)
                if (!string.IsNullOrEmpty(cards.DeckClass))
                {
                    _currentContext.HeroClass = cards.DeckClass;
                    
                    // Start new draft logging if this is pick 1
                    if (cards.PickNumber == 1)
                    {
                        _responseLogger.StartNewDraft(cards.DeckClass);
                    }
                }
                _currentContext.PickNumber = cards.PickNumber;
                _currentContext.CurrentDeck = cards.CurrentDeck ?? _currentContext.CurrentDeck;
                _currentContext.ManaCurve = cards.ManaCurve ?? _currentContext.ManaCurve;
                _currentContext.DraftMode = "ARENA_DRAFT"; // Default for now

                // Calculate scores using the score engine
                _logger.LogInformation("Calling score engine for cards: {Cards}", string.Join(", ", cards.CardNames));
                var scoreResult = await _scoreEngine.CalculateScoresAsync(cards.CardNames, _currentContext);
                _logger.LogInformation("Score engine returned. Enhanced cards: {Count}, Deck metadata: {DeckCount}", 
                    scoreResult?.EnhancedCards?.Count ?? 0, scoreResult?.DeckMetadata?.Count ?? 0);

                // Cache card metadata from enhanced cards (the 3 being evaluated)
                if (scoreResult.EnhancedCards != null)
                {
                    // Ensure coverage structure exists for this class
                    _coverageService.EnsureCoverageStructure(_currentContext.HeroClass);
                    
                    foreach (var enhancedCard in scoreResult.EnhancedCards)
                    {
                        if (enhancedCard is Dictionary<string, object> cardDict)
                        {
                            if (cardDict.TryGetValue("name", out var nameObj) && 
                                cardDict.TryGetValue("mana_cost", out var manaObj) &&
                                cardDict.TryGetValue("rarity", out var rarityObj))
                            {
                                var cardName = nameObj?.ToString();
                                var manaCost = Convert.ToInt32(manaObj ?? 0);
                                var rarity = rarityObj?.ToString() ?? "COMMON";
                                
                                if (!string.IsNullOrEmpty(cardName))
                                {
                                    _coverageService.UpdateCardMetadata(cardName, manaCost, rarity);
                                    _logger.LogDebug($"Cached metadata for {cardName}: {manaCost} mana, {rarity}");
                                    
                                    // Cache coverage buckets
                                    if (cardDict.TryGetValue("coverage", out var coverageObj))
                                    {
                                        // Debug logging to see what type we're getting
                                        if (coverageObj != null)
                                        {
                                            _logger.LogDebug($"Coverage object type for {cardName}: {coverageObj.GetType().Name}");
                                        }
                                        
                                        if (coverageObj is List<string> buckets && buckets.Count > 0)
                                        {
                                            _coverageService.UpdateCardBuckets(cardName, buckets);
                                            _logger.LogDebug($"Cached {buckets.Count} coverage buckets for {cardName} (List<string>)");
                                        }
                                        else if (coverageObj is List<object> coverageList && coverageList.Count > 0)
                                        {
                                            // Fallback for List<object> if needed
                                            var bucketStrings = coverageList.Select(b => b?.ToString()).Where(b => !string.IsNullOrEmpty(b)).ToList();
                                            if (bucketStrings.Count > 0)
                                            {
                                                _coverageService.UpdateCardBuckets(cardName, bucketStrings);
                                                _logger.LogDebug($"Cached {bucketStrings.Count} coverage buckets for {cardName} (List<object>)");
                                            }
                                        }
                                        else if (coverageObj is IEnumerable<object> enumerable)
                                        {
                                            // Handle any other enumerable type
                                            var bucketStrings = enumerable.Select(b => b?.ToString()).Where(b => !string.IsNullOrEmpty(b)).ToList();
                                            if (bucketStrings.Count > 0)
                                            {
                                                _coverageService.UpdateCardBuckets(cardName, bucketStrings);
                                                _logger.LogDebug($"Cached {bucketStrings.Count} coverage buckets for {cardName} (IEnumerable)");
                                            }
                                        }
                                        else
                                        {
                                            _logger.LogWarning($"Coverage object for {cardName} is not a recognized list type: {coverageObj?.GetType().Name ?? "null"}");
                                        }
                                    }
                                    else
                                    {
                                        _logger.LogDebug($"No coverage data found for {cardName}");
                                    }
                                }
                            }
                        }
                    }
                }
                
                // Cache metadata for ALL cards in the current deck
                if (scoreResult.DeckMetadata != null && scoreResult.DeckMetadata.Count > 0)
                {
                    _logger.LogInformation($"Caching metadata for {scoreResult.DeckMetadata.Count} deck cards");
                    foreach (var deckCard in scoreResult.DeckMetadata)
                    {
                        if (deckCard is Dictionary<string, object> cardDict)
                        {
                            if (cardDict.TryGetValue("name", out var nameObj) && 
                                cardDict.TryGetValue("mana_cost", out var manaObj) &&
                                cardDict.TryGetValue("rarity", out var rarityObj))
                            {
                                var cardName = nameObj?.ToString();
                                var manaCost = Convert.ToInt32(manaObj ?? 0);
                                var rarity = rarityObj?.ToString() ?? "COMMON";
                                
                                if (!string.IsNullOrEmpty(cardName))
                                {
                                    _coverageService.UpdateCardMetadata(cardName, manaCost, rarity);
                                    
                                    // Cache coverage buckets for deck cards too
                                    if (cardDict.TryGetValue("coverage", out var coverageObj))
                                    {
                                        if (coverageObj is List<string> buckets && buckets.Count > 0)
                                        {
                                            _coverageService.UpdateCardBuckets(cardName, buckets);
                                        }
                                        else if (coverageObj is List<object> coverageList && coverageList.Count > 0)
                                        {
                                            // Fallback for List<object> if needed
                                            var bucketStrings = coverageList.Select(b => b?.ToString()).Where(b => !string.IsNullOrEmpty(b)).ToList();
                                            if (bucketStrings.Count > 0)
                                            {
                                                _coverageService.UpdateCardBuckets(cardName, bucketStrings);
                                            }
                                        }
                                        else if (coverageObj is IEnumerable<object> enumerable)
                                        {
                                            // Handle any other enumerable type
                                            var bucketStrings = enumerable.Select(b => b?.ToString()).Where(b => !string.IsNullOrEmpty(b)).ToList();
                                            if (bucketStrings.Count > 0)
                                            {
                                                _coverageService.UpdateCardBuckets(cardName, bucketStrings);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    
                    // Force deck tracker to refresh after metadata is cached
                    _logger.LogInformation("Metadata cached, refreshing deck tracker");
                    _eventBus.Publish(new DeckMetadataCachedEvent());
                }

                if (scoreResult.Scores.Any())
                {
                    _logger.LogInformation("Scores calculated: {Scores}", 
                        string.Join(", ", scoreResult.Scores.Select(kvp => $"{kvp.Key}={kvp.Value:F1}")));
                    
                    // Debug logging to track index issue
                    _logger.LogDebug("ScoreResult - RecommendedCard: {Card}, RecommendedIndex: {Index}", 
                        scoreResult.RecommendedCard, scoreResult.RecommendedIndex);
                    
                    // Get win rates for all cards (parallel with score calculation)
                    var isLegendaryPick = cards.PickNumber == 1;
                    _logger.LogInformation("Getting win rates for cards: [{Cards}], isLegendary: {IsLegendary}", 
                        string.Join(", ", cards.CardNames), isLegendaryPick);
                    
                    // Win rates now come from CloudScoreEngine's enhanced_cards
                    var winRates = new Dictionary<string, CardMetadata>();
                    
                    _logger.LogInformation("Score dictionary contains:");
                    foreach (var sc in scoreResult.Scores)
                    {
                        _logger.LogInformation("  - [{Card}] = {Score:F1}", sc.Key, sc.Value);
                    }
                    
                    // PATH A: Instant UI feedback - Publish score data ready event (replaces highlight)
                    _logger.LogInformation("Publishing ScoreDataReadyEvent with {ScoreCount} scores, {CardCount} card names",
                        scoreResult.Scores.Count, cards.CardNames.Count);
                    
                    _eventBus.Publish(new ScoreDataReadyEvent
                    {
                        Scores = scoreResult.Scores,
                        WinRates = winRates,
                        RecommendedIndex = scoreResult.RecommendedIndex,
                        CardNames = cards.CardNames,
                        // Include enhanced data for re-analysis
                        EnhancedCards = scoreResult.EnhancedCards,
                        PickPhase = scoreResult.PickPhase,
                        DeckAnalysis = scoreResult.DeckAnalysis
                    });
                    
                    // OLD: Card highlight removed - scores replace the glow
                    // _eventBus.Publish(new HighlightCardEvent(...))
                    
                    // PATH A2: Still publish ScoresCalculatedEvent for backward compatibility
                    _eventBus.Publish(new ScoresCalculatedEvent(scoreResult.Scores)
                    {
                        RecommendedCard = scoreResult.RecommendedCard,
                        RecommendedIndex = scoreResult.RecommendedIndex
                    });

                    // PATH B: Async Claude AI call (doesn't block UI)
                    // Cancel any previous AI call immediately
                    _currentAiCancellation?.Cancel();
                    
                    // Store the pending request
                    _pendingCardPayload = cards;
                    _pendingScoreResult = scoreResult;
                    
                    // Cancel any existing debounce timer
                    _debounceTimer?.Dispose();
                    
                    // Start a new debounce timer (waits 500ms after last card detection)
                    _logger.LogDebug("Starting debounce timer for Claude call (pick {PickNumber})", cards.PickNumber);
                    _debounceTimer = new System.Threading.Timer(_ =>
                    {
                        // Run the async work on a Task to avoid blocking the timer thread
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                _logger.LogDebug("Debounce timer fired, calling Claude for pick {PickNumber}", _pendingCardPayload.PickNumber);
                                
                                // Create a new cancellation token for this call
                                _currentAiCancellation?.Dispose();
                                _currentAiCancellation = new CancellationTokenSource();
                                
                                // Call Claude with the most recent card selection
                                await CallClaudeAsync(_pendingScoreResult, _pendingCardPayload, _currentContext, _currentAiCancellation.Token);
                            }
                            catch (OperationCanceledException)
                            {
                                _logger.LogDebug("Claude AI call was cancelled after debounce");
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Claude AI call failed after debounce");
                            }
                        });
                    }, null, _debounceDelay, Timeout.InfiniteTimeSpan);
                }
                else
                {
                    _logger.LogWarning("No scores returned from score engine");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing turn");
                // The system should continue even if scoring fails
            }
        }

        private async void OnCardsDetected(CardsDetectedEvent evt)
        {
            _logger.LogInformation("=== OnCardsDetected ENTRY - Pick {PickNumber} ===", evt?.PickNumber ?? -1);
            
            try
            {
                if (evt == null)
                {
                    _logger.LogError("OnCardsDetected received null event!");
                    return;
                }
                
                if (evt.Payload == null)
                {
                    _logger.LogError("OnCardsDetected received event with null payload!");
                    return;
                }
                
                _logger.LogInformation("Processing CardsDetectedEvent: Pick {PickNumber}, Class {Class}, Cards: {Cards}", 
                    evt.PickNumber, evt.Payload.DeckClass, string.Join(", ", evt.Payload.CardNames ?? new List<string>()));
                
                // Process the turn asynchronously
                await ProcessTurnAsync(evt.Payload);
                
                _logger.LogInformation("=== OnCardsDetected COMPLETE - Pick {PickNumber} ===", evt.PickNumber);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ERROR in OnCardsDetected for pick {PickNumber}: {Message}", 
                    evt?.PickNumber ?? -1, ex.Message);
                // Don't rethrow - event handlers should not crash the app
            }
        }
        
        private void OnUserPickedCard(UserPickedCardEvent evt)
        {
            // Update the current deck when a card is picked
            if (!_currentContext.CurrentDeck.Contains(evt.CardName))
            {
                _currentContext.CurrentDeck.Add(evt.CardName);
                _logger.LogInformation("Added {CardName} to deck (now {Count} cards)", 
                    evt.CardName, _currentContext.CurrentDeck.Count);
            }
            
            // Log end of turn for comparison tracking
            _responseLogger.EndTurn(_currentContext.PickNumber);
            
            // If hero class is empty but we have cards, try to infer from card detection
            if (string.IsNullOrEmpty(_currentContext.HeroClass) && _currentContext.CurrentDeck.Count > 0)
            {
                _logger.LogDebug("Hero class empty but deck has cards - waiting for hero detection");
            }
        }

        private async Task CallClaudeAsync(ScoreResult scoreResult, CardPayload cards, DraftContext context, CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogDebug("Starting Claude AI call for pick {PickNumber}", cards.PickNumber);
                
                // Build information matrices for enhanced reasoning
                var matrices = await _matrixBuilder.BuildMatricesAsync(
                    scoreResult, cards, context, cards.PickNumber);
                _logger.LogInformation("Built {Count} matrices for pick {Pick}", 
                    matrices.Matrices.Count, cards.PickNumber);
                
                // Create enhanced payload with scores and full context
                var enhancedPayload = new EnhancedCardPayload
                {
                    CardNames = cards.CardNames,
                    Timestamp = cards.Timestamp,
                    DeckClass = context.HeroClass,  // Use preserved hero class from context
                    PickNumber = cards.PickNumber,
                    CurrentDeck = context.CurrentDeck,  // Use context values which are maintained
                    ManaCurve = context.ManaCurve,      // Use context values which are maintained
                    
                    // Add score information
                    Scores = scoreResult.Scores,
                    RecommendedCard = scoreResult.RecommendedCard,
                    RecommendedIndex = scoreResult.RecommendedIndex,
                    
                    // Add enhanced data from Python scorer
                    EnhancedCards = scoreResult.EnhancedCards,
                    PickPhase = scoreResult.PickPhase,
                    DeckAnalysis = scoreResult.DeckAnalysis,
                    DebugInfo = scoreResult.DebugInfo,
                    
                    // REMOVED: Matrices no longer sent to ChatOverlay (free tier optimization)
                    // Premium dashboard will get matrices from cache
                    InformationMatrices = null
                };
                
                // Create a separate payload WITH matrices for cache/dashboard
                var enhancedPayloadWithMatrices = new EnhancedCardPayload
                {
                    CardNames = cards.CardNames,
                    Timestamp = cards.Timestamp,
                    DeckClass = context.HeroClass,
                    PickNumber = cards.PickNumber,
                    CurrentDeck = context.CurrentDeck,
                    ManaCurve = context.ManaCurve,
                    Scores = scoreResult.Scores,
                    RecommendedCard = scoreResult.RecommendedCard,
                    RecommendedIndex = scoreResult.RecommendedIndex,
                    EnhancedCards = scoreResult.EnhancedCards,
                    PickPhase = scoreResult.PickPhase,
                    DeckAnalysis = scoreResult.DeckAnalysis,
                    DebugInfo = scoreResult.DebugInfo,
                    InformationMatrices = matrices.ToDictionary()
                };
                
                // Store the FULL payload with matrices in cache for dashboard chat access
                _matrixCache.StoreMatrix(enhancedPayloadWithMatrices);
                _logger.LogInformation("Stored FULL payload with {Count} matrices in cache for premium dashboard", 
                    matrices.Matrices.Count);
                
                // Log the Claude request payload (without matrices for ChatOverlay)
                _logger.LogDebug("ChatOverlay Claude request (no matrices): {Payload}", JsonSerializer.Serialize(enhancedPayload));
                
                // Stream Claude's response and collect it for logging
                var fullResponse = new StringBuilder();
                await foreach (var chunk in _aiService.GetRecommendationStreamAsync(enhancedPayload, cancellationToken))
                {
                    // Check for cancellation
                    cancellationToken.ThrowIfCancellationRequested();
                    
                    fullResponse.Append(chunk);
                    _eventBus.Publish(new AiResponseChunkEvent(chunk, isComplete: false));
                }
                
                // Log the complete Claude response
                _logger.LogInformation("Claude response: {Response}", fullResponse.ToString());
                
                // Log to comparison logger
                var recommendedCard = cards.CardNames[scoreResult.RecommendedIndex];
                _responseLogger.LogInitialResponse(
                    cards.PickNumber,
                    _currentContext.HeroClass,
                    cards.CardNames.ToArray(),
                    recommendedCard,
                    fullResponse.ToString(),
                    scoreResult.Scores.Values.ToArray()
                );
                
                // Signal completion
                _eventBus.Publish(new AiResponseChunkEvent("", isComplete: true));
                _logger.LogDebug("Claude AI response completed for pick {PickNumber}", cards.PickNumber);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in CallClaudeAsync for pick {PickNumber}", cards.PickNumber);
                // Publish error message to UI
                _eventBus.Publish(new AiResponseChunkEvent(
                    "AI recommendation unavailable. Using score-based recommendation.", 
                    isComplete: true));
            }
        }
        
        public void Dispose()
        {
            _debounceTimer?.Dispose();
            _currentAiCancellation?.Cancel();
            _currentAiCancellation?.Dispose();
            _subscription?.Dispose();
        }
    }
}