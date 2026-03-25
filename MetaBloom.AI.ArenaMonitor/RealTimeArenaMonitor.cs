using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HackF5.UnitySpy.HearthstoneLib;
using HackF5.UnitySpy.HearthstoneLib.MemoryUpdate;
using HackF5.UnitySpy.HearthstoneLib.Detail.MemoryUpdate;

namespace MetaBloom.AI.ArenaMonitor
{
    /// <summary>
    /// Advanced Arena monitor that uses the built-in memory update system
    /// for efficient real-time monitoring of Arena draft changes
    /// </summary>
    public class RealTimeArenaMonitor
    {
        private MindVision mindVision;
        private bool isRunning = false;
        private readonly bool ownsMinVision;
        private readonly string _logPath;
        private System.Threading.Timer _forceCheckTimer;
        
        // Track previous card options to detect actual changes
        private List<string> _lastCardOptionIds = new List<string>();
        private int _draftSceneLogCounter = 0;
        private bool _lastDraftScreenHidden = false;
        private List<string> _lastPackageCardIds = new List<string>();
        
        // Retry and resilience state
        private DateTime _lastRetryReset = DateTime.MinValue;
        private int _consecutiveFailures = 0;
        private const int MAX_CONSECUTIVE_FAILURES = 3;
        private DateTime _lastSuccessfulDetection = DateTime.MinValue;
        
        // Draft step transition tracking
        private DraftSlotType? _lastDraftStep = null;
        private bool _wasInCardSelection = false;

        // Events for Arena draft changes
        public event EventHandler<ArenaHeroOptionsEventArgs> HeroOptionsChanged;
        public event EventHandler<ArenaCardOptionsEventArgs> CardOptionsChanged;
        public event EventHandler<ArenaCardPickEventArgs> CardPicked;
        public event EventHandler<ArenaDeckChangedEventArgs> DeckChanged;
        public event EventHandler<ArenaLegendaryModalEventArgs> LegendaryModalStateChanged;
        public event EventHandler CardSelectionExited;

        // New constructor that accepts external MindVision instance
        public RealTimeArenaMonitor(MindVision externalMindVision)
        {
            mindVision = externalMindVision ?? throw new ArgumentNullException(nameof(externalMindVision));
            ownsMinVision = false;
            _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "overlay_debug.log");
            LogToFile("RealTimeArenaMonitor: Using external MindVision instance");
        }

        // Legacy constructor for backward compatibility
        public RealTimeArenaMonitor()
        {
            try
            {
                mindVision = new MindVision();
                ownsMinVision = true;
                _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "overlay_debug.log");
                LogToFile("RealTimeArenaMonitor: Created with new MindVision instance");
                Console.WriteLine("Connected to Hearthstone successfully!");
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to connect to Hearthstone: {ex.Message}", ex);
            }
        }

        public void StartMonitoring()
        {
            if (isRunning) return;
            
            isRunning = true;
            Console.WriteLine("Starting real-time Arena monitoring...");
            
            // Use the built-in memory update system for efficient monitoring
            mindVision.ListenForChanges(500, OnMemoryUpdate); // Check every 500ms
            
            // AGGRESSIVE: Also force a check every 500ms regardless of changes
            // This ensures we keep trying even when memory doesn't change
            _forceCheckTimer = new System.Threading.Timer(ForceCardCheck, null, 1000, 500);
            LogToFile("Started force check timer - will check every 500ms");
        }

        public DeckInfo GetDeckInfo()
        {
            try
            {
                var info = mindVision.GetNumberOfCardsInArenaDraftDeck();
                if (info != null)
                {
                    return new DeckInfo
                    {
                        CardCount = info.Item1,
                        HeroCardId = info.Item2
                    };
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error getting deck info: {ex.Message}");
            }
            return null;
        }

        public void StopMonitoring()
        {
            if (!isRunning) return;
            
            isRunning = false;
            mindVision.StopListening();
            _forceCheckTimer?.Dispose();
            Console.WriteLine("Stopped Arena monitoring.");
        }
        
        // AGGRESSIVE: Force check for cards even when memory hasn't changed
        private void ForceCardCheck(object state)
        {
            if (!isRunning) return;
            
            try
            {
                // Only force check if we're in DRAFT scene
                var sceneMode = mindVision.GetSceneMode();
                if (sceneMode != SceneModeEnum.DRAFT) return;
                
                var draftStep = mindVision.GetArenaDraftStep();
                
                // PATTERN FIX: Relaxed validation during transitions
                // Don't require DRAFT_SLOT_CARD as it may be NONE during transitions
                // Instead, try to get cards and validate the result
                if (_consecutiveFailures > 0 || draftStep == DraftSlotType.DRAFT_SLOT_NONE)
                {
                    LogToFile($"FORCE CHECK: Failures={_consecutiveFailures}, Step={draftStep} - attempting card detection");
                    
                    // Try to get cards - the fixed ReadCardOptions will handle transitional states
                    try
                    {
                        var cards = mindVision.GetArenaCardOptions();
                        
                        if (cards != null && cards.Count == 3)
                        {
                            LogToFile($"FORCE CHECK SUCCESS: Found {cards.Count} cards despite step={draftStep}!");
                            // Process the cards
                            ProcessDetectedCards(cards);
                            _consecutiveFailures = 0; // Reset on success
                        }
                        else if (cards != null)
                        {
                            LogToFile($"FORCE CHECK: Invalid card count {cards.Count}");
                        }
                    }
                    catch (Exception ex)
                    {
                        LogToFile($"FORCE CHECK error: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                LogToFile($"Force check error: {ex.Message}");
            }
        }

        private void OnMemoryUpdate(object updateResult)
        {
            if (!isRunning) return;

            try
            {
                var result = updateResult as MemoryUpdateResult;
                if (result == null || !result.HasUpdates) return;

                // CRITICAL: Validate we're in DRAFT scene before processing any arena events
                var currentScene = result.CurrentScene ?? mindVision.GetSceneMode();
                if (currentScene != SceneModeEnum.DRAFT)
                {
                    // Not in draft mode - reset failure tracking
                    if (_consecutiveFailures > 0 || _wasInCardSelection)
                    {
                        LogToFile("Left DRAFT scene - resetting all tracking state");
                        ResetFailureTracking();
                        _wasInCardSelection = false;
                        _lastDraftStep = null;
                    }
                    return;
                }
                
                // We're in DRAFT scene - log this periodically for debugging
                if (_draftSceneLogCounter++ % 10 == 0) // Log every 10th update (5 seconds)
                {
                    LogToFile($"RealTimeArenaMonitor: In DRAFT scene, checking for updates...");
                }

                // Get the current draft step to differentiate hero vs card selection
                var draftStep = mindVision.GetArenaDraftStep();
                
                // Track draft step transitions for navigation detection
                bool draftStepChanged = draftStep != _lastDraftStep;
                bool enteringCardSelection = false;
                bool leavingCardSelection = false;
                
                if (draftStepChanged && draftStep.HasValue)
                {
                    LogToFile($"Draft step changed: {_lastDraftStep} → {draftStep}");
                    
                    // Detect transitions
                    enteringCardSelection = (draftStep == DraftSlotType.DRAFT_SLOT_CARD && 
                                            _lastDraftStep != DraftSlotType.DRAFT_SLOT_CARD);
                    
                    leavingCardSelection = (_lastDraftStep == DraftSlotType.DRAFT_SLOT_CARD && 
                                           draftStep != DraftSlotType.DRAFT_SLOT_CARD);
                    
                    _lastDraftStep = draftStep;
                }
                
                // CRITICAL: Clear state when LEAVING card selection (back button pressed)
                if (leavingCardSelection)
                {
                    LogToFile("Left card selection (back button?) - clearing card state and hiding overlays");
                    ClearCardState();
                    _wasInCardSelection = false;
                    
                    // Fire event to hide overlays
                    OnCardSelectionExited();
                    return;
                }
                
                // CRITICAL: When ENTERING card selection, force fresh detection with stabilization
                if (enteringCardSelection)
                {
                    LogToFile("Entered card selection - implementing state stabilization pattern");
                    _lastCardOptionIds.Clear(); // Force cards to be seen as "new"
                    _wasInCardSelection = true;
                    _consecutiveFailures = 0; // Reset failures for fresh start
                    
                    // PATTERN: State Stabilization (ROBUST-MEMORY-READING-PATTERNS.md#state-stabilization)
                    // Wait for memory to stabilize after navigation
                    System.Threading.Tasks.Task.Run(async () =>
                    {
                        LogToFile("Starting 500ms stabilization delay after entering card selection");
                        await System.Threading.Tasks.Task.Delay(500);
                        
                        // Progressive retry pattern with exponential backoff
                        int[] delays = { 0, 100, 200, 400, 800 };
                        for (int attempt = 0; attempt < delays.Length; attempt++)
                        {
                            if (attempt > 0)
                            {
                                LogToFile($"Progressive retry attempt {attempt + 1}, waiting {delays[attempt]}ms");
                                await System.Threading.Tasks.Task.Delay(delays[attempt]);
                            }
                            
                            try
                            {
                                var cards = mindVision.GetArenaCardOptions();
                                if (cards != null && cards.Count == 3)
                                {
                                    LogToFile($"State stabilized! Found {cards.Count} cards on attempt {attempt + 1}");
                                    ProcessDetectedCards(cards);
                                    break;
                                }
                                else
                                {
                                    LogToFile($"Attempt {attempt + 1}: Cards not ready yet (got {cards?.Count ?? 0})");
                                }
                            }
                            catch (Exception ex)
                            {
                                LogToFile($"Attempt {attempt + 1} error: {ex.Message}");
                            }
                        }
                    });
                }
                
                // Check for hero options changes (only process if in hero selection)
                if (result.ArenaHeroOptions != null && result.ArenaHeroOptions.Count > 0)
                {
                    if (draftStep == DraftSlotType.DRAFT_SLOT_HERO)
                    {
                        OnHeroOptionsChanged(new ArenaHeroOptionsEventArgs
                        {
                            HeroOptions = result.ArenaHeroOptions,
                            IsHeroSelection = true
                        });
                    }
                    else
                    {
                        Console.WriteLine($"Ignoring hero options - not in hero selection step (current: {draftStep})");
                    }
                }

                // Check for card options - we need to detect even if they haven't "changed" according to MindVision
                // because MindVision's change detection might miss transitions
                
                // Check for cards when in DRAFT scene
                // PATTERN: Relaxed validation - try to get cards regardless of draft step
                // The fixed ReadCardOptions will handle validation internally
                if (draftStep == DraftSlotType.DRAFT_SLOT_CARD || draftStep == DraftSlotType.DRAFT_SLOT_NONE || enteringCardSelection)
                {
                    // Log every attempt so we can see if polling continues
                    if (_consecutiveFailures > 0 || _draftSceneLogCounter % 5 == 0 || enteringCardSelection)
                    {
                        LogToFile($"Card check - Draft step: {draftStep}, Failures: {_consecutiveFailures}, Poll #{_draftSceneLogCounter}, EnteringSelection: {enteringCardSelection}");
                    }
                    
                    // PATTERN: Progressive retry with state verification
                    var currentCardOptions = mindVision.GetArenaCardOptions();
                    
                    if (currentCardOptions != null && currentCardOptions.Count == 3)
                    {
                        // Success! We found cards even though draft step might be wrong
                        _consecutiveFailures = 0;
                        
                        // Check if these are different cards than last time
                        var currentIds = currentCardOptions.Select(c => c.CardId).ToList();
                        bool hasChanged = !currentIds.SequenceEqual(_lastCardOptionIds);
                        
                        if (hasChanged || enteringCardSelection)  // Process if new cards OR just entered
                        {
                            var logMsg = $"RealTimeArenaMonitor: Card options detected! Cards: [{string.Join(",", currentIds)}] (Draft step: {draftStep})";
                            Console.WriteLine(logMsg);
                            LogToFile(logMsg);
                            _lastCardOptionIds = currentIds;
                            
                            var pickNumber = mindVision.GetArenaCurrentDraftSlot() ?? 0;
                            LogToFile($"RealTimeArenaMonitor: Current pick number from memory: {pickNumber}");
                            
                            // Allow even with pick number 0 if we have valid cards
                            if (pickNumber == 0)
                            {
                                LogToFile("RealTimeArenaMonitor: Pick number is 0 but we have 3 card options - allowing draft");
                                pickNumber = 1; // Default to 1 if not set
                            }
                            
                            LogToFile($"RealTimeArenaMonitor: Firing CardOptionsChanged event with {currentCardOptions.Count} cards, pick #{pickNumber}");
                            OnCardOptionsChanged(new ArenaCardOptionsEventArgs
                            {
                                CardOptions = currentCardOptions,
                                PickNumber = pickNumber
                            });
                        }
                        else
                        {
                            // Cards haven't changed - don't fire event
                            // This prevents duplicate events when polling shows same cards
                        }
                    }
                    else if (_lastCardOptionIds.Count > 0)
                    {
                        // Cards disappeared - clear our tracking
                        Console.WriteLine("Card options disappeared - clearing tracking");
                        _lastCardOptionIds.Clear();
                    }
                }

                // Check for card picks
                if (result.ArenaLatestCardPick != null)
                {
                    OnCardPicked(new ArenaCardPickEventArgs
                    {
                        CardPick = result.ArenaLatestCardPick
                    });
                }

                // Check for deck changes
                if (result.ArenaCurrentCardsInDeck != null)
                {
                    var deck = mindVision.GetArenaDeck();
                    OnDeckChanged(new ArenaDeckChangedEventArgs
                    {
                        Deck = deck,
                        CardCount = result.ArenaCurrentCardsInDeck.Value
                    });
                }
                
                // Check for legendary modal state changes - use BOTH signals for reliability
                bool currentModalOpen = false;
                
                // Method 1: Check ArenaDraftScreenHidden flag
                if (result.ArenaDraftScreenHidden.HasValue)
                {
                    currentModalOpen = result.ArenaDraftScreenHidden.Value;
                }
                
                // Method 2: Check for package cards (more reliable for legendary groups)
                if (result.ArenaPackageCardOptions != null && result.ArenaPackageCardOptions.Count > 0)
                {
                    currentModalOpen = true;
                    // Update our tracked package cards
                    if (!result.ArenaPackageCardOptions.SequenceEqual(_lastPackageCardIds))
                    {
                        LogToFile($"RealTimeArenaMonitor: Package cards detected: {string.Join(", ", result.ArenaPackageCardOptions)}");
                        _lastPackageCardIds = new List<string>(result.ArenaPackageCardOptions);
                    }
                }
                else if (result.ArenaPackageCardOptions != null && result.ArenaPackageCardOptions.Count == 0)
                {
                    // Empty list means we checked but no cards - don't treat as state change
                    // This prevents the flicker issue
                }
                
                // Only fire event if state actually changed
                if (currentModalOpen != _lastDraftScreenHidden)
                {
                    LogToFile($"RealTimeArenaMonitor: Legendary modal state changed: {_lastDraftScreenHidden} -> {currentModalOpen}");
                    _lastDraftScreenHidden = currentModalOpen;
                    
                    if (!currentModalOpen && _lastPackageCardIds.Count > 0)
                    {
                        // Modal closing - clear package cards
                        _lastPackageCardIds.Clear();
                    }
                    
                    OnLegendaryModalStateChanged(new ArenaLegendaryModalEventArgs
                    {
                        IsModalOpen = currentModalOpen,
                        PackageCards = currentModalOpen ? _lastPackageCardIds : null
                    });
                }
            }
            catch (Exception ex)
            {
                // Log but don't crash - next polling cycle will try again
                LogToFile($"Memory update cycle error (non-fatal): {ex.Message}");
            }
        }
        
        // Resilient card detection with AGGRESSIVE MindVision restart
        private List<ArenaCardOption> TryGetCardsResilient(bool forceRetry = false)
        {
            // Reset failure count if enough time passed (fresh start)
            if (DateTime.Now - _lastRetryReset > TimeSpan.FromSeconds(5))
            {
                if (_consecutiveFailures > 0)
                {
                    LogToFile($"Resetting failure count after 5 seconds (was {_consecutiveFailures})");
                }
                _consecutiveFailures = 0;
                _lastRetryReset = DateTime.Now;
            }
            
            // Disable aggressive restart - it's causing infinite loops
            // The real issue is that GetArenaDraftStep() is not detecting card selection
            // if (_consecutiveFailures >= 2)
            // {
            //     LogToFile($"AGGRESSIVE MODE: {_consecutiveFailures} failures - restarting MindVision!");
            //     RestartMindVisionMonitoring();
            //     _consecutiveFailures = 1;  
            //     System.Threading.Thread.Sleep(200);
            //     LogToFile("MindVision restarted - attempting detection again...");
            // }
            
            try 
            {
                LogToFile($"TryGetCardsResilient: Attempting to get cards (attempt {_consecutiveFailures + 1})");
                
                // Single attempt per polling cycle (no tight retry loop)
                var cards = mindVision.GetArenaCardOptions();
                
                if (cards != null && cards.Count == 3)
                {
                    // Success! Reset failure tracking
                    _consecutiveFailures = 0;
                    _lastSuccessfulDetection = DateTime.Now;
                    LogToFile($"Successfully detected {cards.Count} cards after {_consecutiveFailures} failures");
                    return cards;
                }
                
                // Invalid result but no exception
                if (cards != null)
                {
                    LogToFile($"Card detection returned invalid count: {cards.Count} (expected 3)");
                }
                else
                {
                    LogToFile("Card detection returned null");
                }
                _consecutiveFailures++;
                return null;
            }
            catch (OverflowException)
            {
                // Memory not ready - this is expected sometimes
                LogToFile($"Memory overflow during card detection - attempt {_consecutiveFailures + 1}/{MAX_CONSECUTIVE_FAILURES}");
                _consecutiveFailures++;
                return null;  // Will retry next polling cycle
            }
            catch (Exception ex)
            {
                // Unexpected error
                LogToFile($"Card detection error: {ex.Message} - attempt {_consecutiveFailures + 1}/{MAX_CONSECUTIVE_FAILURES}");
                _consecutiveFailures++;
                return null;
            }
        }
        
        // Clear card tracking state
        private void ClearCardState()
        {
            _lastCardOptionIds.Clear();
            _consecutiveFailures = 0;
            // Don't clear _lastDraftStep - we need it for transition detection
        }
        
        // Reset failure tracking when leaving draft
        private void ResetFailureTracking()
        {
            if (_consecutiveFailures > 0)
            {
                LogToFile($"Resetting failure tracking (had {_consecutiveFailures} failures)");
                _consecutiveFailures = 0;
                _lastRetryReset = DateTime.MinValue;
            }
        }
        
        // Fire event when leaving card selection
        protected virtual void OnCardSelectionExited()
        {
            CardSelectionExited?.Invoke(this, EventArgs.Empty);
        }
        
        // Process successfully detected cards
        private void ProcessDetectedCards(List<ArenaCardOption> cards)
        {
            if (cards == null || cards.Count != 3) return;
            
            var currentIds = cards.Select(c => c.CardId).ToList();
            
            // Check if these are new cards
            if (!currentIds.SequenceEqual(_lastCardOptionIds))
            {
                LogToFile($"Processing new cards: {string.Join(",", currentIds)}");
                _lastCardOptionIds = currentIds;
                
                // Get pick number
                var pickNumber = mindVision.GetArenaCurrentDraftSlot() ?? 1;
                
                // Fire event
                OnCardOptionsChanged(new ArenaCardOptionsEventArgs
                {
                    CardOptions = cards,
                    PickNumber = pickNumber
                });
                
                // Reset failure count on success
                _consecutiveFailures = 0;
            }
        }
        
        // AGGRESSIVE: Restart MindVision monitoring to force fresh state
        private void RestartMindVisionMonitoring()
        {
            try
            {
                LogToFile("KILLING MindVision monitoring...");
                
                // Stop the current monitoring
                if (isRunning)
                {
                    isRunning = false;
                    mindVision.StopListening();
                    LogToFile("MindVision monitoring STOPPED");
                }
                
                // Wait a moment for cleanup
                System.Threading.Thread.Sleep(100);
                
                // Force MindVision to re-read memory state
                LogToFile("RESTARTING MindVision monitoring...");
                isRunning = true;
                
                // Restart with fresh state
                mindVision.ListenForChanges(500, OnMemoryUpdate);
                LogToFile("MindVision monitoring RESTARTED - fresh state!");
            }
            catch (Exception ex)
            {
                LogToFile($"Failed to restart MindVision: {ex.Message}");
                // Try to at least get it running again
                if (!isRunning)
                {
                    isRunning = true;
                    mindVision.ListenForChanges(500, OnMemoryUpdate);
                }
            }
        }

        // Manual methods for immediate data retrieval
        public List<string> GetCurrentHeroOptions()
        {
            return mindVision.GetArenaHeroOptions();
        }

        public List<ArenaCardOption> GetCurrentCardOptions()
        {
            return mindVision.GetArenaCardOptions();
        }

        public IDeck GetCurrentDeck()
        {
            try
            {
                return mindVision.GetArenaDeck();
            }
            catch (Exception ex)
            {
                // Log error but don't crash
                return null;
            }
        }

        public IArenaInfo GetArenaInfo()
        {
            return mindVision.GetArenaInfo();
        }

        public DraftSlotType? GetDraftStep()
        {
            return mindVision.GetArenaDraftStep();
        }

        public bool IsInDraftMode()
        {
            var sceneMode = mindVision.GetSceneMode();
            return sceneMode == SceneModeEnum.DRAFT;
        }
        
        /// <summary>
        /// Validates if we're in a valid arena card draft (scene + step + pick number)
        /// </summary>
        public bool IsInValidArenaCardDraft()
        {
            // First check if we're in draft scene
            var sceneMode = mindVision.GetSceneMode();
            if (sceneMode != SceneModeEnum.DRAFT)
            {
                Console.WriteLine($"RealTimeArenaMonitor: Not in draft scene: {sceneMode} (expected DRAFT)");
                return false;
            }
            
            // Then check if we're in card selection (not hero selection)
            var draftStep = mindVision.GetArenaDraftStep();
            if (draftStep != DraftSlotType.DRAFT_SLOT_CARD)
            {
                Console.WriteLine($"RealTimeArenaMonitor: Not in card selection step: {draftStep} (expected DRAFT_SLOT_CARD)");
                return false;
            }
            
            // Finally validate pick number
            var pickNumber = mindVision.GetArenaCurrentDraftSlot();
            
            // IMPORTANT: When resuming a draft, the pick number might be null or 0 initially
            // In this case, check if we have card options displayed
            if (pickNumber == null || pickNumber == 0)
            {
                var cardOptions = mindVision.GetArenaCardOptions();
                if (cardOptions != null && cardOptions.Count == 3)
                {
                    Console.WriteLine($"RealTimeArenaMonitor: Pick number is {pickNumber} but we have 3 card options - allowing draft");
                    return true;  // We have valid card options even if pick number isn't set yet
                }
            }
            
            var isValid = pickNumber >= 1 && pickNumber <= 35;
            
            if (!isValid)
            {
                Console.WriteLine($"RealTimeArenaMonitor: Invalid pick number: {pickNumber} (expected 1-35)");
            }
            else
            {
                Console.WriteLine($"RealTimeArenaMonitor: Valid arena card draft - Scene: {sceneMode}, Step: {draftStep}, Pick: {pickNumber}");
            }
            
            return isValid;
        }



        protected virtual void OnHeroOptionsChanged(ArenaHeroOptionsEventArgs e)
        {
            HeroOptionsChanged?.Invoke(this, e);
        }

        protected virtual void OnCardOptionsChanged(ArenaCardOptionsEventArgs e)
        {
            CardOptionsChanged?.Invoke(this, e);
        }

        protected virtual void OnCardPicked(ArenaCardPickEventArgs e)
        {
            CardPicked?.Invoke(this, e);
        }

        protected virtual void OnDeckChanged(ArenaDeckChangedEventArgs e)
        {
            DeckChanged?.Invoke(this, e);
        }
        
        protected virtual void OnLegendaryModalStateChanged(ArenaLegendaryModalEventArgs e)
        {
            LegendaryModalStateChanged?.Invoke(this, e);
        }

        public void Dispose()
        {
            StopMonitoring();
        }
        
        private void LogToFile(string message)
        {
            try
            {
                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                File.AppendAllText(_logPath, $"[{timestamp}] {message}{Environment.NewLine}");
            }
            catch
            {
                // Silent fail for debug logging
            }
        }
    }

    // Event argument classes
    public class ArenaHeroOptionsEventArgs : EventArgs
    {
        public List<string> HeroOptions { get; set; }
        public bool IsHeroSelection { get; set; }
    }

    public class ArenaCardOptionsEventArgs : EventArgs
    {
        public List<ArenaCardOption> CardOptions { get; set; }
        public int PickNumber { get; set; }
    }

    public class ArenaCardPickEventArgs : EventArgs
    {
        public ArenaCardPick CardPick { get; set; }
    }

    public class ArenaDeckChangedEventArgs : EventArgs
    {
        public IDeck Deck { get; set; }
        public int CardCount { get; set; }
    }
    
    public class ArenaLegendaryModalEventArgs : EventArgs
    {
        public bool IsModalOpen { get; set; }
        public List<string> PackageCards { get; set; }
    }

    public class DeckInfo
    {
        public int CardCount { get; set; }
        public string HeroCardId { get; set; }
    }
}
