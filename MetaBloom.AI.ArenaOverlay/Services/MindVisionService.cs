using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using HackF5.UnitySpy.HearthstoneLib;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Singleton service that manages all MindVision memory reading operations.
    /// Consolidates access to prevent multiple instances and conflicts.
    /// </summary>
    public class MindVisionService : IMindVisionService, IDisposable
    {
        private readonly ILogger<MindVisionService> _logger;
        private MindVision _mindVision;  // Not readonly - will create lazily
        private DispatcherTimer _sceneCheckTimer;
        
        private SceneModeEnum? _lastScene;
        private DraftSlotType? _lastDraftStep;
        private int? _lastPickNumber;
        private bool _isMonitoring;
        private readonly string _logPath;
        private bool _mindVisionFailed = false;  // Track if MindVision failed to initialize properly
        
        public bool IsMonitoringActive => _isMonitoring;
        
        public event EventHandler<SceneChangedEventArgs> SceneChanged;
        public event EventHandler<DraftStateChangedEventArgs> DraftStateChanged;
        
        public MindVisionService(ILogger<MindVisionService> logger)
        {
            _logger = logger;
            _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mindvision_debug.log");
            
            // Don't create MindVision here - wait until Hearthstone is running
            LogToFile("MindVisionService constructor complete - MindVision will be created when needed");
            _logger.LogInformation("MindVisionService initialized - MindVision creation deferred");
        }
        
        private bool EnsureMindVisionInitialized()
        {
            // If we have a working MindVision instance, check if it's still valid
            if (_mindVision != null && !_mindVisionFailed) 
            {
                if (IsMindVisionProperlyAttached(_mindVision))
                {
                    return true;
                }
                else
                {
                    // MindVision exists but isn't properly attached
                    LogToFile("MindVision instance exists but is not properly attached, will recreate");
                    _mindVisionFailed = true;
                    DisposeMindVision();
                }
            }
            
            // Try to create and validate MindVision with retries
            const int maxAttempts = 10;
            const int delayMs = 500;
            
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    LogToFile($"Attempting to create MindVision instance (attempt {attempt}/{maxAttempts})...");
                    _mindVision = new MindVision();
                    
                    // Validate the new instance is PROPERLY attached
                    if (IsMindVisionProperlyAttached(_mindVision))
                    {
                        _logger.LogInformation("MindVision instance created and properly attached (attempt {Attempt})", attempt);
                        LogToFile($"MindVision instance created and properly attached after {attempt} attempt(s)");
                        _mindVisionFailed = false;
                        return true;
                    }
                    else
                    {
                        LogToFile($"MindVision created but not properly attached (attempt {attempt})");
                        DisposeMindVision();
                        
                        if (attempt < maxAttempts)
                        {
                            LogToFile($"Waiting {delayMs}ms before retry...");
                            System.Threading.Thread.Sleep(delayMs);
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogToFile($"MindVision creation failed (attempt {attempt}): {ex.Message}");
                    DisposeMindVision();
                    
                    if (attempt < maxAttempts)
                    {
                        System.Threading.Thread.Sleep(delayMs);
                    }
                }
            }
            
            _logger.LogWarning("Failed to create properly attached MindVision after {MaxAttempts} attempts", maxAttempts);
            LogToFile($"Failed to create properly attached MindVision after {maxAttempts} attempts");
            _mindVisionFailed = true;
            return false;
        }
        
        /// <summary>
        /// Validates that MindVision is properly attached and can read game memory
        /// </summary>
        private bool IsMindVisionProperlyAttached(MindVision mindVision)
        {
            if (mindVision == null) return false;
            
            try
            {
                // Test 1: Can we read the scene?
                var scene = mindVision.GetSceneMode();
                
                // Test 2: Is the scene valid (not null/empty)?
                // Empty scene means Unity objects aren't accessible yet
                if (scene == null || scene.ToString() == "")
                {
                    LogToFile("MindVision validation failed: Scene is null or empty");
                    return false;
                }
                
                // Test 3: Can we access other critical objects?
                // Try to check if we can read arena info (even if null, shouldn't throw)
                try
                {
                    var testArenaInfo = mindVision.GetArenaDeck();
                    // Don't care about the value, just that we didn't crash
                }
                catch (Exception ex)
                {
                    LogToFile($"MindVision validation failed: Cannot access game objects - {ex.Message}");
                    return false;
                }
                
                LogToFile($"MindVision validation successful: Scene={scene}");
                return true;
            }
            catch (Exception ex)
            {
                LogToFile($"MindVision validation failed with exception: {ex.Message}");
                return false;
            }
        }
        
        private void DisposeMindVision()
        {
            // MindVision doesn't implement IDisposable, just null it out
            _mindVision = null;
        }
        
        #region Scene Detection
        
        public SceneModeEnum? GetCurrentScene()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) 
                {
                    LogToFile("GetCurrentScene: MindVision not initialized");
                    return null;
                }
                
                var scene = _mindVision.GetSceneMode();
                
                // Log every 10 calls to track what's happening
                if (_sceneCheckCount++ % 10 == 0)
                {
                    LogToFile($"GetCurrentScene: Returned {scene} (call #{_sceneCheckCount})");
                }
                
                return scene;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting current scene");
                LogToFile($"GetCurrentScene error: {ex.Message}");
                return null;
            }
        }
        
        private int _sceneCheckCount = 0;
        
        public bool IsInArenaDraft()
        {
            var scene = GetCurrentScene();
            return scene == SceneModeEnum.DRAFT;
        }
        
        public bool IsInArenaCardSelection()
        {
            if (!IsInArenaDraft()) return false;
            
            var step = GetDraftStep();
            return step == DraftSlotType.DRAFT_SLOT_CARD;
        }
        
        public bool IsInArenaHeroSelection()
        {
            if (!IsInArenaDraft()) return false;
            
            var step = GetDraftStep();
            return step == DraftSlotType.DRAFT_SLOT_HERO;
        }
        
        public bool IsInValidArenaCardDraft()
        {
            if (!IsInArenaCardSelection()) return false;
            
            var pickNumber = GetCurrentDraftSlot();
            return pickNumber >= 1 && pickNumber <= 35;
        }
        
        
        #endregion
        
        #region Arena-Specific
        
        public DraftSlotType? GetDraftStep()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return null;
                return _mindVision.GetArenaDraftStep();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting draft step");
                return null;
            }
        }
        
        public int? GetCurrentDraftSlot()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return null;
                return _mindVision.GetArenaCurrentDraftSlot();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting current draft slot");
                return null;
            }
        }
        
        public List<ArenaCardOption> GetArenaCardOptions()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return new List<ArenaCardOption>();
                return _mindVision.GetArenaCardOptions() ?? new List<ArenaCardOption>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting arena card options");
                return new List<ArenaCardOption>();
            }
        }
        
        public List<string> GetArenaHeroOptions()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return new List<string>();
                return _mindVision.GetArenaHeroOptions() ?? new List<string>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting arena hero options");
                return new List<string>();
            }
        }
        
        public IDeck GetArenaDeck()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return null;
                return _mindVision.GetArenaDeck();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting arena deck");
                return null;
            }
        }
        
        public Tuple<int, string> GetNumberOfCardsInArenaDraftDeck()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return null;
                return _mindVision.GetNumberOfCardsInArenaDraftDeck();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting number of cards in draft deck");
                return null;
            }
        }
        
        #endregion
        
        #region Match Information
        
        public IMatchInfo GetMatchInfo()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return null;
                return _mindVision.GetMatchInfo();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting match info");
                return null;
            }
        }
        
        public long? GetSelectedDeckId()
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return null;
                return _mindVision.GetSelectedDeckId();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting selected deck ID");
                return null;
            }
        }
        
        public IDeck GetActiveDeck(long deckId)
        {
            try
            {
                if (!EnsureMindVisionInitialized()) return null;
                return _mindVision.GetActiveDeck(deckId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting active deck for ID {DeckId}", deckId);
                return null;
            }
        }
        
        #endregion
        
        #region Monitoring
        
        public void StartSceneMonitoring()
        {
            if (_isMonitoring) 
            {
                _logger.LogDebug("Scene monitoring already active, skipping duplicate start");
                return;
            }
            
            // Create timer on UI thread if not already created
            if (_sceneCheckTimer == null)
            {
                if (Application.Current?.Dispatcher != null)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        _sceneCheckTimer = new DispatcherTimer
                        {
                            Interval = TimeSpan.FromMilliseconds(500) // Check every 500ms
                        };
                        _sceneCheckTimer.Tick += OnSceneCheckTick;
                        // MUST start timer on same thread where it was created
                        _sceneCheckTimer.Start();
                    });
                    _isMonitoring = true;
                }
                else
                {
                    // Fallback: create timer on current thread (should be UI thread when called)
                    _sceneCheckTimer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(500)
                    };
                    _sceneCheckTimer.Tick += OnSceneCheckTick;
                    _sceneCheckTimer.Start();
                    _isMonitoring = true;
                }
            }
            else
            {
                // Timer already exists, just start it
                _isMonitoring = true;
                _sceneCheckTimer.Start();
            }
            
            // Get initial state
            _lastScene = GetCurrentScene();
            _lastDraftStep = GetDraftStep();
            _lastPickNumber = GetCurrentDraftSlot();
            
            _logger.LogInformation("Started scene monitoring - Initial scene: {Scene}, Draft step: {Step}", 
                _lastScene, _lastDraftStep);
            LogToFile($"Scene monitoring started - Scene: {_lastScene}, Step: {_lastDraftStep}");
            LogToFile($"Timer started: {_sceneCheckTimer != null}, Timer is enabled: {_sceneCheckTimer?.IsEnabled ?? false}");
        }
        
        public void StopSceneMonitoring()
        {
            if (!_isMonitoring) return;
            
            _isMonitoring = false;
            _sceneCheckTimer.Stop();
            
            _logger.LogInformation("Stopped scene monitoring");
            LogToFile("Scene monitoring stopped");
        }
        
        private void OnSceneCheckTick(object sender, EventArgs e)
        {
            try
            {
                // Add logging to verify timer is actually running
                if (DateTime.Now.Second % 5 == 0) // Log every 5 seconds
                {
                    LogToFile($"Scene check tick at {DateTime.Now:HH:mm:ss} - Monitoring: {_isMonitoring}");
                }
                
                // Check for scene change
                var currentScene = GetCurrentScene();
                
                // Log scene state periodically for debugging
                if (DateTime.Now.Second % 10 == 0) // Log every 10 seconds
                {
                    LogToFile($"Current scene check: {currentScene} (last: {_lastScene})");
                }
                
                // Handle null scene transitions properly
                bool sceneChanged = false;
                if (_lastScene == null && currentScene != null)
                {
                    sceneChanged = true; // Transition from null to a scene
                }
                else if (_lastScene != null && currentScene == null)
                {
                    sceneChanged = true; // Transition from a scene to null
                }
                else if (_lastScene != null && currentScene != null && _lastScene != currentScene)
                {
                    sceneChanged = true; // Transition between two different scenes
                }
                
                if (sceneChanged)
                {
                    _logger.LogInformation("Scene changed from {Old} to {New}", _lastScene, currentScene);
                    LogToFile($"Scene changed: {_lastScene} -> {currentScene}");
                    
                    OnSceneChanged(new SceneChangedEventArgs(_lastScene, currentScene));
                    _lastScene = currentScene;
                }
                
                // If in draft, check for draft state changes
                if (currentScene == SceneModeEnum.DRAFT)
                {
                    var currentStep = GetDraftStep();
                    var currentPickNumber = GetCurrentDraftSlot();
                    
                    if (currentStep != _lastDraftStep || currentPickNumber != _lastPickNumber)
                    {
                        _logger.LogDebug("Draft state changed - Step: {OldStep}->{NewStep}, Pick: {OldPick}->{NewPick}",
                            _lastDraftStep, currentStep, _lastPickNumber, currentPickNumber);
                        LogToFile($"Draft state changed - Step: {_lastDraftStep}->{currentStep}, Pick: {_lastPickNumber}->{currentPickNumber}");
                        
                        OnDraftStateChanged(new DraftStateChangedEventArgs(
                            true, currentStep, currentPickNumber));
                        
                        _lastDraftStep = currentStep;
                        _lastPickNumber = currentPickNumber;
                    }
                }
                else if (_lastScene == SceneModeEnum.DRAFT)
                {
                    // Just left draft
                    OnDraftStateChanged(new DraftStateChangedEventArgs(false, null, null));
                    _lastDraftStep = null;
                    _lastPickNumber = null;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in scene check timer");
            }
        }
        
        protected virtual void OnSceneChanged(SceneChangedEventArgs e)
        {
            SceneChanged?.Invoke(this, e);
        }
        
        protected virtual void OnDraftStateChanged(DraftStateChangedEventArgs e)
        {
            DraftStateChanged?.Invoke(this, e);
        }
        
        public MindVision GetMindVisionInstance()
        {
            EnsureMindVisionInitialized();
            return _mindVision;
        }
        
        #endregion
        
        #region Helpers
        
        private void LogToFile(string message)
        {
            try
            {
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                File.AppendAllText(_logPath, $"[{timestamp}] {message}{Environment.NewLine}");
            }
            catch
            {
                // Silent fail for debug logging
            }
        }
        
        #endregion
        
        #region IDisposable
        
        public void ResetMindVision()
        {
            _logger.LogInformation("Resetting MindVision instance for fresh initialization");
            LogToFile("ResetMindVision called - forcing recreation of MindVision instance");
            
            _mindVisionFailed = false;
            DisposeMindVision();
            
            // Try to create a properly attached instance immediately
            // This will retry up to 10 times with delays
            LogToFile("Attempting to create properly attached MindVision after reset...");
            EnsureMindVisionInitialized();
        }
        
        public void Dispose()
        {
            StopSceneMonitoring();
            _sceneCheckTimer?.Stop();
            
            DisposeMindVision();
            
            _logger.LogInformation("MindVisionService disposed");
            LogToFile("MindVisionService disposed");
        }
        
        #endregion
    }
}