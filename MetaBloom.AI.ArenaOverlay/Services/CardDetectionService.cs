using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaMonitor;
using HackF5.UnitySpy.HearthstoneLib;
using HackF5.UnitySpy.HearthstoneLib.Detail.CardTranslation;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    public enum CardDetectionState
    {
        NotStarted,
        WaitingForHearthstone,
        Initializing,
        Ready,
        InArenaLobby,
        InArenaCardSelection,
        InOtherMode,
        Error
    }

    public class CardDetectionService : ICardDetectionService
    {
        private readonly ILogger<CardDetectionService> _logger;
        private readonly IEventBus _eventBus;
        private readonly IMindVisionService _mindVisionService;
        private RealTimeArenaMonitor _arenaMonitor;
        private HSCardTranslator _cardTranslator;
        private bool _isCardTranslatorReady = false;
        private int _currentPickNumber = 0;
        private string _currentDeckClass = "";
        private List<string> _currentDeck = new List<string>();
        private int _heroDetectionAttempts = 0;
        private List<string> _lastKnownDeckCardIds = new List<string>();  // Track raw card IDs from memory
        private bool _isInitialDeckLoadComplete = false;  // Flag to prevent treating initial deck load as new picks
        private CardDetectionState _currentState = CardDetectionState.NotStarted;
        private CardDetectionState _lastLoggedState = CardDetectionState.NotStarted;

        public CardDetectionService(ILogger<CardDetectionService> logger, IEventBus eventBus, IMindVisionService mindVisionService)
        {
            _logger = logger;
            _eventBus = eventBus;
            _mindVisionService = mindVisionService;
            
            // Subscribe to scene changes to detect when entering draft
            _mindVisionService.SceneChanged += OnSceneChanged;
        }
        
        private void UpdateState(CardDetectionState newState, string additionalInfo = null)
        {
            _currentState = newState;
            
            // Only log if state actually changed
            if (newState != _lastLoggedState)
            {
                var logMessage = $"Card detection state: {_lastLoggedState} -> {newState}";
                if (!string.IsNullOrEmpty(additionalInfo))
                {
                    logMessage += $" ({additionalInfo})";
                }
                
                // Choose appropriate log level based on state
                switch (newState)
                {
                    case CardDetectionState.Error:
                        _logger.LogError(logMessage);
                        break;
                    case CardDetectionState.WaitingForHearthstone:
                    case CardDetectionState.InOtherMode:
                        _logger.LogDebug(logMessage);  // These are normal states, use Debug
                        break;
                    default:
                        _logger.LogInformation(logMessage);
                        break;
                }
                
                LogToFile(logMessage);
                _lastLoggedState = newState;
            }
        }
        
        public void StartDetection()
        {
            try
            {
                UpdateState(CardDetectionState.Initializing);
                
                // Initialize arena monitor with shared MindVision instance
                var mindVision = _mindVisionService.GetMindVisionInstance();
                if (mindVision == null)
                {
                    UpdateState(CardDetectionState.WaitingForHearthstone);
                    _logger.LogInformation("MindVision not available yet, will retry when Hearthstone is detected");
                    
                    // Don't throw or return error - just wait for Hearthstone
                    // OverlayManager will call StartDetection again when Hearthstone is detected
                    return;
                }
                
                // Check if we already have an arena monitor (in case StartDetection is called twice)
                if (_arenaMonitor != null)
                {
                    _logger.LogDebug("Arena monitor already initialized, skipping duplicate initialization");
                    return;
                }
                
                _arenaMonitor = new RealTimeArenaMonitor(mindVision);
                _arenaMonitor.CardOptionsChanged += OnCardOptionsChanged;
                _arenaMonitor.CardPicked += OnCardPicked;
                _arenaMonitor.DeckChanged += OnDeckChanged;
                
                _arenaMonitor.StartMonitoring();
                
                // Start scene monitoring in MindVisionService
                _mindVisionService.StartSceneMonitoring();
                
                // Initialize card translator AFTER arena monitor is ready
                InitializeCardTranslator();
                
                // Deck loading will happen after both card translator AND arena monitor are ready
                // See InitializeCardTranslator() -> LoadExistingDeck()
                
                UpdateState(CardDetectionState.Ready);
                _logger.LogInformation("Card detection service started successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start card detection service");
                UpdateState(CardDetectionState.Error, ex.Message);
                // Don't throw - per CLAUDE.md event handlers shouldn't throw
            }
        }
        
        private async Task LoadExistingDeckAsync()
        {
            await LoadExistingDeckCore();
        }
        
        private async Task LoadExistingDeckCore()
        {
            try
                {
                    _logger.LogInformation("LoadExistingDeck called - attempting to load existing deck");
                    
                    // Wait for arena monitor to be ready
                    if (_arenaMonitor == null)
                    {
                        LogToFile("LoadExistingDeck: Arena monitor not ready, waiting...");
                        await System.Threading.Tasks.Task.Delay(1000); // Wait for initialization
                        
                        if (_arenaMonitor == null)
                        {
                            LogToFile("LoadExistingDeck: Arena monitor still null after wait, aborting");
                            return;
                        }
                    }
                    
                    // Retry mechanism for first startup
                    int retryCount = 0;
                    const int maxRetries = 3;
                    IDeck deck = null;
                    
                    while (retryCount < maxRetries && deck == null)
                    {
                        if (retryCount > 0)
                        {
                            LogToFile($"LoadExistingDeck: Retry attempt {retryCount} after delay...");
                            await System.Threading.Tasks.Task.Delay(500); // Wait 500ms between retries
                        }
                        
                        // Try to get deck info
                        LogToFile($"LoadExistingDeck: Attempting to get current deck info (attempt {retryCount + 1})...");
                        deck = _arenaMonitor?.GetCurrentDeck();
                        retryCount++;
                    }
                    if (deck != null)
                    {
                        LogToFile($"Got deck info - HeroCardId: '{deck.HeroCardId}', HeroClass: {deck.HeroClass}");
                        _currentPickNumber = deck.DeckList?.Count ?? 0;
                        
                        // Initialize _currentDeck with existing cards
                        if (deck.DeckList != null && deck.DeckList.Count > 0)
                        {
                            _currentDeck.Clear();
                            _lastKnownDeckCardIds.Clear();
                            
                            // IMPORTANT: Populate _lastKnownDeckCardIds BEFORE any deck change events fire
                            // This prevents treating existing cards as new picks
                            foreach (var cardId in deck.DeckList)
                            {
                                _lastKnownDeckCardIds.Add(cardId);
                            }
                            
                            // Now populate display names
                            foreach (var cardId in deck.DeckList)
                            {
                                var cardName = GetCardDisplayName(cardId);
                                _currentDeck.Add(cardName);
                            }
                            
                            LogToFile($"Initialized deck with {_currentDeck.Count} existing cards");
                            LogToFile($"Set _lastKnownDeckCardIds to track {_lastKnownDeckCardIds.Count} existing cards");
                            
                            // Mark initial load as complete to prevent firing pick events
                            _isInitialDeckLoadComplete = true;
                        }
                        
                        // If we didn't get hero class from logs, try from deck
                        if (string.IsNullOrEmpty(_currentDeckClass))
                        {
                            // Try HeroCardId first
                            if (!string.IsNullOrEmpty(deck.HeroCardId))
                            {
                                _currentDeckClass = GetHeroClassFromCardId(deck.HeroCardId);
                            }
                            
                            // If that didn't work, try HeroClass integer
                            if (string.IsNullOrEmpty(_currentDeckClass) && deck.HeroClass > 0)
                            {
                                _currentDeckClass = GetHeroClassFromInt(deck.HeroClass);
                            }
                            
                            // Log hero detection result once
                            _logger.LogDebug($"Hero class detection: CardId='{deck.HeroCardId}', ClassInt={deck.HeroClass} -> Result='{_currentDeckClass ?? "Unknown"}'");
                        }
                        
                        if (_currentPickNumber > 0)
                        {
                            _logger.LogInformation($"Resumed draft at pick {_currentPickNumber} with class {_currentDeckClass}");
                            if (_currentDeck.Count > 0)
                            {
                                _logger.LogInformation($"Loaded existing deck with {_currentDeck.Count} cards: {string.Join(", ", _currentDeck.Take(5))}...");
                            }
                        }
                    }
                    else
                    {
                        LogToFile("GetCurrentDeck returned null after retries, trying GetDeckInfo...");
                        // Fallback to GetDeckInfo with retry
                        retryCount = 0;
                        DeckInfo deckInfo = null;
                        
                        while (retryCount < maxRetries && deckInfo == null)
                        {
                            if (retryCount > 0)
                            {
                                await System.Threading.Tasks.Task.Delay(500);
                            }
                            deckInfo = _arenaMonitor.GetDeckInfo();
                            retryCount++;
                        }
                        if (deckInfo != null)
                        {
                            LogToFile($"Got deckInfo - HeroCardId: '{deckInfo.HeroCardId}', CardCount: {deckInfo.CardCount}");
                            if (deckInfo.CardCount > 0)
                            {
                                _currentPickNumber = deckInfo.CardCount;
                            }
                            if (string.IsNullOrEmpty(_currentDeckClass))
                            {
                                _currentDeckClass = GetHeroClassFromCardId(deckInfo.HeroCardId);
                                _logger.LogDebug($"Hero class from deckInfo: '{deckInfo.HeroCardId}' -> '{_currentDeckClass ?? "Unknown"}'");
                            }
                            if (_currentPickNumber > 0 || !string.IsNullOrEmpty(_currentDeckClass))
                            {
                                _logger.LogInformation($"Resumed draft at pick {_currentPickNumber} with class {_currentDeckClass}");
                            }
                        }
                        else
                        {
                            LogToFile("Both GetCurrentDeck and GetDeckInfo returned null - checking if this is a new draft (turn 1)...");
                            
                            // Check if we're in a draft scene with card options (indicating turn 1 of a new draft)
                            try
                            {
                                var currentOptions = _arenaMonitor?.GetCurrentCardOptions();
                                if (currentOptions != null && currentOptions.Count == 3)
                                {
                                    LogToFile($"Found {currentOptions.Count} card options with no existing deck - this is turn 1 of a new draft!");
                                    _currentPickNumber = 0;
                                    _currentDeck.Clear();
                                    _lastKnownDeckCardIds.Clear();
                                    _isInitialDeckLoadComplete = true; // Mark as complete since there's no existing deck to load
                                    _logger.LogInformation("New draft detected at turn 1 - initialized with empty deck");
                                }
                                else
                                {
                                    LogToFile("No card options found - no draft in progress or memory not ready");
                                }
                            }
                            catch (Exception optionsEx)
                            {
                                LogToFile($"Error checking for card options (MindVision issue): {optionsEx.Message}");
                                // If we can't read card options due to MindVision errors, assume it's turn 1 if we're in DRAFT scene
                                if (_mindVisionService?.IsInArenaDraft() == true)
                                {
                                    LogToFile("MindVision error but in DRAFT scene - assuming turn 1 of new draft");
                                    _currentPickNumber = 0;
                                    _currentDeck.Clear();
                                    _lastKnownDeckCardIds.Clear();
                                    _isInitialDeckLoadComplete = true;
                                    _logger.LogInformation("New draft assumed at turn 1 (MindVision read error)");
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not initialize deck state");
                }
        }
        
        public void StopDetection()
        {
            try
            {
                _arenaMonitor?.StopMonitoring();
                _arenaMonitor = null;
                
                
                _logger.LogInformation("Card detection service stopped");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error stopping card detection service");
            }
        }
        
        private void RefreshCurrentCardOptions()
        {
            try
            {
                LogToFile("RefreshCurrentCardOptions: Checking for current card options to refresh...");
                
                // Get current card options from arena monitor
                var currentOptions = _arenaMonitor?.GetCurrentCardOptions();
                if (currentOptions != null && currentOptions.Count > 0)
                {
                    LogToFile($"RefreshCurrentCardOptions: Found {currentOptions.Count} card options, re-triggering detection with translator ready");
                    
                    // Create event args and trigger the detection again
                    var eventArgs = new ArenaCardOptionsEventArgs 
                    { 
                        CardOptions = currentOptions 
                    };
                    
                    // Re-trigger the card detection with translator now ready
                    LogToFile($"RefreshCurrentCardOptions: Re-detecting with proper translation");
                    OnCardOptionsChanged(this, eventArgs);
                }
                else
                {
                    LogToFile("RefreshCurrentCardOptions: No current card options to refresh");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not refresh card options");
                LogToFile($"RefreshCurrentCardOptions error: {ex.Message}");
            }
        }
        
        private void OnSceneChanged(object sender, SceneChangedEventArgs e)
        {
            try
            {
                LogToFile($"Scene changed: {e.OldScene} -> {e.NewScene}");
                
                // When entering draft scene, check if card options are already displayed
                if (e.NewScene == HackF5.UnitySpy.HearthstoneLib.SceneModeEnum.DRAFT)
                {
                    UpdateState(CardDetectionState.InArenaLobby, "Entered draft scene");
                    LogToFile("Entered DRAFT scene - implementing 1000ms stabilization delay");
                    
                    // PATTERN: Post-navigation delay (HEARTHSTONE-ARENA-IMPLEMENTATION.md#timing-considerations)
                    // 500-1000ms minimum delay after scene transition
                    Task.Run(async () =>
                    {
                        await Task.Delay(1000); // Increased from 500ms per documentation
                        LogToFile("Stabilization delay complete - checking for card selection");
                        
                        // Progressive retry pattern for scene transition
                        int[] retryDelays = { 0, 200, 400, 800 };
                        bool cardsFound = false;
                        
                        for (int attempt = 0; attempt < retryDelays.Length && !cardsFound; attempt++)
                        {
                            if (attempt > 0)
                            {
                                LogToFile($"Retry attempt {attempt + 1} after {retryDelays[attempt]}ms");
                                await Task.Delay(retryDelays[attempt]);
                            }
                            
                            // Check if we're in card selection and have options
                            if (_mindVisionService.IsInArenaCardSelection())
                            {
                                LogToFile($"Attempt {attempt + 1}: In arena card selection - refreshing card options");
                                RefreshCurrentCardOptions();
                                
                                // Verify if refresh worked
                                await Task.Delay(100);
                                var currentOptions = _arenaMonitor?.GetCurrentCardOptions();
                                if (currentOptions != null && currentOptions.Count == 3)
                                {
                                    LogToFile($"Success! Cards detected on attempt {attempt + 1}");
                                    cardsFound = true;
                                }
                            }
                            else
                            {
                                LogToFile($"Attempt {attempt + 1}: Not in card selection yet");
                            }
                        }
                        
                        if (!cardsFound)
                        {
                            LogToFile("Failed to detect cards after all retry attempts");
                        }
                    });
                }
                else if (e.OldScene == HackF5.UnitySpy.HearthstoneLib.SceneModeEnum.DRAFT)
                {
                    // Left draft mode
                    UpdateState(CardDetectionState.InOtherMode, $"Now in {e.NewScene}");
                }
                else if (e.NewScene != HackF5.UnitySpy.HearthstoneLib.SceneModeEnum.DRAFT)
                {
                    // In some other mode
                    UpdateState(CardDetectionState.InOtherMode, $"In {e.NewScene}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling scene change");
                LogToFile($"OnSceneChanged error: {ex.Message}");
            }
        }
        
        private void InitializeCardTranslator()
        {
            try
            {
                _logger.LogInformation("Initializing card translator");
                _cardTranslator = new HSCardTranslator();
                
                // Initialize asynchronously
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    try
                    {
                        await _cardTranslator.InitializeAsync();
                        _isCardTranslatorReady = _cardTranslator.IsInitialized;
                        
                        if (_isCardTranslatorReady)
                        {
                            _logger.LogInformation("Card translator initialized successfully");
                            
                            // Now load existing deck if any (after translator is ready)
                            await LoadExistingDeckAsync();
                            
                            // Trigger a refresh of current card options if any are displayed
                            // This happens AFTER deck is loaded so context is correct
                            RefreshCurrentCardOptions();
                        }
                        else
                        {
                            _logger.LogWarning("Card translator failed to initialize");
                            
                            // Still try to load deck even without translator
                            _ = LoadExistingDeckAsync();
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Card translator initialization error");
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create card translator");
            }
        }
        
        private void OnCardOptionsChanged(object sender, ArenaCardOptionsEventArgs e)
        {
            try
            {
                LogToFile($"OnCardOptionsChanged fired - {e.CardOptions?.Count ?? 0} options");
                if (e.CardOptions == null || e.CardOptions.Count == 0)
                    return;
                
                // CRITICAL: Validate we're in a valid arena card draft
                // NOTE: We removed the strict IsInValidArenaCardDraft check because it's too restrictive
                // when resuming drafts (pick number might be 0). Instead, we validate:
                // 1. We have exactly 3 cards (arena always shows 3)
                // 2. We're in DRAFT scene (checked by RealTimeArenaMonitor)
                // 3. We have a hero selected (checked below)
                
                // The RealTimeArenaMonitor already validated we're in DRAFT scene and DRAFT_SLOT_CARD
                // because it wouldn't fire CardOptionsChanged otherwise (see RealTimeArenaMonitor.OnMemoryUpdate)
                LogToFile("Cards detected in draft mode - proceeding with validation");
                _logger.LogInformation("CardDetectionService: Cards detected, validating for draft mode");
                
                // Validate we have exactly 3 cards (arena always presents 3 choices)
                if (e.CardOptions.Count != 3)
                {
                    _logger.LogInformation("CardDetectionService: VALIDATION FAILED - Card count {Count}, expected 3", e.CardOptions.Count);
                    LogToFile($"Invalid card count: {e.CardOptions.Count} - expected 3, ignoring");
                    return;
                }
                
                // Validate hero is selected (not in hero selection phase)
                // This must happen BEFORE we process the cards
                if (string.IsNullOrEmpty(_currentDeckClass))
                {
                    _logger.LogDebug("Hero class not set, attempting detection before processing cards");
                    DetectHeroClass(); // Try to detect from memory
                    
                    if (string.IsNullOrEmpty(_currentDeckClass))
                    {
                        _logger.LogInformation("CardDetectionService: VALIDATION FAILED - No hero class detected, likely hero selection");
                        LogToFile("No hero class after detection attempt - probably hero selection screen, ignoring");
                        return;
                    }
                    else
                    {
                        _logger.LogInformation("Hero class detected during validation: {HeroClass}", _currentDeckClass);
                        LogToFile($"Hero class detected during validation: {_currentDeckClass}");
                    }
                }

                // Use MindVision as the single source of truth for pick number
                var actualDraftSlot = _mindVisionService.GetCurrentDraftSlot();
                
                // Validate and use MindVision's draft slot
                if (actualDraftSlot.HasValue && actualDraftSlot.Value >= 1 && actualDraftSlot.Value <= 30)
                {
                    _currentPickNumber = actualDraftSlot.Value;
                    _logger.LogDebug($"Draft slot from MindVision: {_currentPickNumber}");
                    UpdateState(CardDetectionState.InArenaCardSelection, $"Pick #{_currentPickNumber}");
                }
                else
                {
                    // This is normal when not in draft or between picks
                    _logger.LogDebug($"Draft slot not available from MindVision: {actualDraftSlot}");
                    
                    if (_currentPickNumber == 0)
                    {
                        try
                        {
                            var deckInfo = _arenaMonitor.GetDeckInfo();
                            if (deckInfo != null && deckInfo.CardCount > 0)
                            {
                                _currentPickNumber = deckInfo.CardCount + 1;
                                _logger.LogInformation($"Fallback: Initialized pick number to {_currentPickNumber} based on deck size");
                            }
                            else
                            {
                                _currentPickNumber = 1;
                                _logger.LogInformation("Fallback: No existing deck found - starting at turn 1");
                            }
                        }
                        catch
                        {
                            _currentPickNumber = 1;
                        }
                    }
                }
                
                var cardNames = new List<string>();
                bool hasRawIds = false;
                foreach (var option in e.CardOptions)
                {
                    string cardName = GetCardDisplayName(option.CardId);
                    // Check if we're getting raw IDs (not translated)
                    if (cardName == option.CardId && cardName.Contains("_"))
                    {
                        hasRawIds = true;
                    }
                    cardNames.Add(cardName);
                }

                // Don't send if translator isn't ready and we have raw IDs
                if (hasRawIds && !_isCardTranslatorReady)
                {
                    LogToFile($"Skipping event - translator not ready, have raw IDs");
                    return;
                }

                // Log if we're sending with empty deck on a mid-draft pick
                if (_currentPickNumber > 1 && _currentDeck.Count == 0)
                {
                    LogToFile($"WARNING: Sending pick {_currentPickNumber} with empty deck - translator might not be ready");
                }
                
                var payload = new CardPayload
                {
                    CardNames = cardNames,
                    PickNumber = _currentPickNumber,
                    DeckClass = _currentDeckClass,
                    CurrentDeck = new List<string>(_currentDeck),
                    ManaCurve = CalculateManaCurve(_currentDeck),
                    Timestamp = DateTime.UtcNow
                };

                // This should not happen anymore due to earlier validation, but kept as safety net
                if (string.IsNullOrEmpty(_currentDeckClass))
                {
                    _logger.LogWarning("Hero class still empty after validation - this shouldn't happen");
                    LogToFile("WARNING: Hero class empty after validation phase - unexpected state");
                }

                _logger.LogInformation($"Cards detected - Pick #{_currentPickNumber}: {string.Join(", ", cardNames)}");
                
                // Log comprehensive validation state for debugging
                LogToFile($"VALIDATION PASSED - Hero: '{_currentDeckClass}', Pick: {_currentPickNumber}, Cards: {e.CardOptions.Count}");
                LogToFile($"Publishing CardsDetectedEvent with: {string.Join(", ", cardNames)}");
                
                // Emit event through EventBus
                _eventBus.Publish(new CardsDetectedEvent(payload));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing card options");
            }
        }
        
        private void OnCardPicked(object sender, ArenaCardPickEventArgs e)
        {
            // This method is kept for compatibility but is no longer used
            // We now track card picks via OnDeckChanged which is more reliable
            try
            {
                LogToFile($"OnCardPicked fired (legacy) - CardId: {e.CardPick?.CardId}");
                _logger.LogDebug("OnCardPicked event received (legacy method - now using deck tracking)");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in legacy OnCardPicked handler");
            }
        }
        
        private void OnDeckChanged(object sender, ArenaDeckChangedEventArgs e)
        {
            try
            {
                _logger.LogInformation($"Deck changed: {e.CardCount} cards");
                LogToFile($"OnDeckChanged: CardCount={e.CardCount}, Deck is null? {e.Deck == null}");
                
                // Reset if new draft started
                if (e.CardCount == 0)
                {
                    _currentPickNumber = 0;
                    _currentDeck.Clear();
                    _lastKnownDeckCardIds.Clear();
                    _logger.LogInformation("New draft detected - resetting state");
                    LogToFile("New draft detected - resetting all tracking lists");
                    return;
                }
                
                // Check if we have a deck with cards
                if (e.Deck != null && e.Deck.DeckList != null && e.Deck.DeckList.Count > 0)
                {
                    LogToFile($"Deck has {e.Deck.DeckList.Count} cards, comparing with {_lastKnownDeckCardIds.Count} known cards");
                    
                    // Log first few cards for debugging
                    if (e.Deck.DeckList.Count > 0 && _lastKnownDeckCardIds.Count == 0)
                    {
                        LogToFile($"First 5 cards in deck: {string.Join(", ", e.Deck.DeckList.Take(5))}");
                    }
                    
                    // Find new cards that weren't in our last known deck
                    var newCardIds = e.Deck.DeckList.Except(_lastKnownDeckCardIds).ToList();
                    
                    if (newCardIds.Count > 0)
                    {
                        // Check if this is the initial deck load (all cards are "new" because _lastKnownDeckCardIds was empty)
                        bool isInitialLoad = _lastKnownDeckCardIds.Count == 0 && e.Deck.DeckList.Count > 1;
                        
                        if (isInitialLoad)
                        {
                            LogToFile($"Initial deck load detected - {newCardIds.Count} existing cards found, NOT firing pick events");
                            
                            // Just add cards to our tracking without firing events
                            foreach (var cardId in newCardIds)
                            {
                                string cardName = GetCardDisplayName(cardId);
                                _currentDeck.Add(cardName);
                                LogToFile($"Loaded existing card: {cardName} (ID: {cardId})");
                            }
                        }
                        else
                        {
                            LogToFile($"Found {newCardIds.Count} new card(s) in deck!");
                            
                            foreach (var cardId in newCardIds)
                            {
                                string cardName = GetCardDisplayName(cardId);
                                _currentDeck.Add(cardName);
                                
                                _logger.LogInformation($"Card picked: {cardName} (detected via deck change)");
                                LogToFile($"Card picked: {cardName} (ID: {cardId}) - Deck now has {_currentDeck.Count} cards");
                                
                                // Publish event for UI to update
                                _eventBus.Publish(new UserPickedCardEvent(cardName, _currentDeck.Count - 1));
                            }
                            
                            // The RealTimeArenaMonitor will detect new card options via memory polling
                            LogToFile("Card picked - RealTimeArenaMonitor will detect new options via memory");
                        }
                    }
                    else
                    {
                        LogToFile("No new cards detected in deck change");
                    }
                    
                    // ALWAYS update our tracking list to stay in sync with actual deck
                    _lastKnownDeckCardIds = e.Deck.DeckList.ToList();
                    
                    // If our tracked deck count doesn't match actual deck count, resync
                    if (_currentDeck.Count != e.Deck.DeckList.Count)
                    {
                        _logger.LogWarning($"Deck count mismatch! Tracked: {_currentDeck.Count}, Actual: {e.Deck.DeckList.Count}. Resyncing...");
                        LogToFile($"WARNING: Deck count mismatch detected. Rebuilding deck list from memory.");
                        
                        // Rebuild the current deck from scratch
                        _currentDeck.Clear();
                        foreach (var cardId in e.Deck.DeckList)
                        {
                            string cardName = GetCardDisplayName(cardId);
                            _currentDeck.Add(cardName);
                        }
                        
                        // Update pick number based on deck size
                        _currentPickNumber = _currentDeck.Count;
                        LogToFile($"Resync complete. Deck has {_currentDeck.Count} cards, pick number is {_currentPickNumber}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing deck change");
                LogToFile($"Error in OnDeckChanged: {ex.Message}");
            }
        }
        
        private string GetCardDisplayName(string memoryId)
        {
            if (string.IsNullOrEmpty(memoryId))
            {
                _logger.LogWarning("GetCardDisplayName called with empty memoryId");
                return "[Invalid Card ID]";
            }

            _logger.LogDebug($"GetCardDisplayName: Attempting to translate '{memoryId}'");
            _logger.LogDebug($"Translator ready: {_isCardTranslatorReady}, Translator initialized: {_cardTranslator?.IsInitialized}");

            // Try translation if available
            if (_isCardTranslatorReady && _cardTranslator?.IsInitialized == true)
            {
                try
                {
                    string translatedName = _cardTranslator.TranslateId(memoryId);
                    _logger.LogDebug($"Translation result: '{memoryId}' -> '{translatedName}'");
                    
                    if (translatedName != memoryId)
                    {
                        _logger.LogDebug($"SUCCESS: Translated '{memoryId}' to '{translatedName}'");
                        return translatedName;
                    }
                    else
                    {
                        _logger.LogWarning($"FAILED: Translator returned same ID '{memoryId}' - card not found in database");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, $"Translation error for card {memoryId}");
                }
            }
            else
            {
                _logger.LogWarning($"Translator not ready for '{memoryId}' - Ready: {_isCardTranslatorReady}, Init: {_cardTranslator?.IsInitialized}");
            }

            // Fallback to raw ID
            _logger.LogWarning($"Using fallback raw ID for '{memoryId}'");
            return memoryId;
        }
        
        private void DetectHeroClass()
        {
            try
            {
                // Try to detect hero from memory
                var deck = _arenaMonitor?.GetCurrentDeck();
                if (deck != null)
                {
                    // Try HeroCardId first
                    if (!string.IsNullOrEmpty(deck.HeroCardId))
                    {
                        _currentDeckClass = GetHeroClassFromCardId(deck.HeroCardId);
                        if (!string.IsNullOrEmpty(_currentDeckClass))
                        {
                            _logger.LogInformation($"Detected hero class from card ID '{deck.HeroCardId}': {_currentDeckClass}");
                            _heroDetectionAttempts = 0; // Reset on success
                            return;
                        }
                    }
                    
                    // If that didn't work, try HeroClass integer
                    if (string.IsNullOrEmpty(_currentDeckClass) && deck.HeroClass > 0)
                    {
                        _currentDeckClass = GetHeroClassFromInt(deck.HeroClass);
                        if (!string.IsNullOrEmpty(_currentDeckClass))
                        {
                            _logger.LogInformation($"Detected hero class from class ID {deck.HeroClass}: {_currentDeckClass}");
                            _heroDetectionAttempts = 0; // Reset on success
                            return;
                        }
                    }
                    
                    // Log single detection attempt summary if no class found
                    _logger.LogDebug($"Hero detection attempt: CardId='{deck.HeroCardId}', ClassInt={deck.HeroClass} -> No result");
                }
                
                // Final fallback to GetDeckInfo
                if (string.IsNullOrEmpty(_currentDeckClass))
                {
                    var deckInfo = _arenaMonitor?.GetDeckInfo();
                    if (deckInfo != null)
                    {
                        if (!string.IsNullOrEmpty(deckInfo.HeroCardId))
                        {
                            _currentDeckClass = GetHeroClassFromCardId(deckInfo.HeroCardId);
                            if (!string.IsNullOrEmpty(_currentDeckClass))
                            {
                                _logger.LogInformation($"Detected hero class from deck info '{deckInfo.HeroCardId}': {_currentDeckClass}");
                                _heroDetectionAttempts = 0; // Reset on success
                            }
                            else
                            {
                                _logger.LogDebug($"Hero detection fallback failed: deckInfo.HeroCardId='{deckInfo.HeroCardId}'");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error during hero class detection");
            }
        }
        
        private string GetHeroClassFromCardId(string heroCardId)
        {
            
            // Map hero card IDs to class names - includes all known variants
            var heroMap = new Dictionary<string, string>
            {
                { "HERO_01", "WARRIOR" },
                { "HERO_01a", "WARRIOR" },
                { "HERO_01b", "WARRIOR" },
                { "HERO_02", "SHAMAN" },
                { "HERO_02a", "SHAMAN" },
                { "HERO_02b", "SHAMAN" },
                { "HERO_03", "ROGUE" },
                { "HERO_03a", "ROGUE" },
                { "HERO_04", "PALADIN" },
                { "HERO_04a", "PALADIN" },
                { "HERO_05", "HUNTER" },
                { "HERO_05a", "HUNTER" },
                { "HERO_06", "DRUID" },
                { "HERO_06a", "DRUID" },
                { "HERO_07", "WARLOCK" },
                { "HERO_07a", "WARLOCK" },
                { "HERO_08", "MAGE" },
                { "HERO_08a", "MAGE" },
                { "HERO_08b", "MAGE" },
                { "HERO_09", "PRIEST" },
                { "HERO_09a", "PRIEST" },
                { "HERO_10", "DEMON_HUNTER" },
                { "HERO_10a", "DEMON_HUNTER" },
                { "HERO_11", "DEATH_KNIGHT" },
                { "HERO_11a", "DEATH_KNIGHT" }
            };

            // Try exact match first
            if (heroMap.TryGetValue(heroCardId, out var heroClass))
            {
                return heroClass;
            }
            
            // If not found, try to extract base hero number from variants like HERO_09av, HERO_09_skin, etc.
            if (!string.IsNullOrEmpty(heroCardId) && heroCardId.StartsWith("HERO_"))
            {
                // Extract the numeric part (e.g., "09" from "HERO_09av")
                var match = System.Text.RegularExpressions.Regex.Match(heroCardId, @"HERO_(\d+)");
                if (match.Success)
                {
                    var baseHeroId = $"HERO_{match.Groups[1].Value}";
                    if (heroMap.TryGetValue(baseHeroId, out heroClass))
                    {
                        return heroClass;
                    }
                }
            }
            
            // Log unknown hero card ID at debug level
            _logger.LogDebug($"Unknown hero card ID: '{heroCardId}'");
            
            return "";
        }

        private string GetHeroClassFromInt(int heroClassId)
        {
            // Map hero class integers to class names
            // Based on Hearthstone's internal enum
            var classMap = new Dictionary<int, string>
            {
                { 1, "DEATH_KNIGHT" },
                { 2, "DRUID" },
                { 3, "HUNTER" },
                { 4, "MAGE" },
                { 5, "PALADIN" },
                { 6, "PRIEST" },
                { 7, "ROGUE" },
                { 8, "SHAMAN" },
                { 9, "WARLOCK" },
                { 10, "WARRIOR" },
                { 11, "DEMON_HUNTER" }
            };
            return classMap.TryGetValue(heroClassId, out var className) ? className : "MAGE";
        }

        private Dictionary<int, int> CalculateManaCurve(List<string> deck)
        {
            var curve = new Dictionary<int, int>();
            
            // Initialize curve
            for (int i = 0; i <= 10; i++)
            {
                curve[i] = 0;
            }
            
            // This is a simplified implementation
            // In a real scenario, you'd look up the mana cost of each card
            foreach (var card in deck)
            {
                // For now, just distribute evenly across the curve
                // This should be replaced with actual card cost lookup
                var cost = Math.Min(deck.IndexOf(card) % 8, 7);
                curve[cost]++;
            }
            
            return curve;
        }
        
        private void LogToFile(string message)
        {
            try
            {
                var logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "overlay_debug.log");
                File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss.fff}] CardDetectionService: {message}\n");
            }
            catch { }
        }
    }
}
