using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using MetaBloom.AI.ArenaOverlay.Views;
using MetaBloom.AI.ArenaOverlay.ViewModels;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Initializes and coordinates overlay windows through WindowManager
    /// </summary>
    public class OverlayManager
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<OverlayManager> _logger;
        private readonly IWindowManager _windowManager;
        private readonly IHeroDetectionService _heroDetectionService;
        private readonly ICardDetectionService _cardDetectionService;
        private ChatOverlay _chatOverlay;
        private ScoreOverlay _scoreOverlay;
        private HeroWinrateOverlay _heroWinrateOverlay;
        private InteractionOverlay _interactionOverlay;
        private CoverageOverlay _coverageOverlay;
        private DeckTrackerOverlay _deckTrackerOverlay;
        private DispatcherTimer _hearthstoneWatcher;

        public OverlayManager(
            IServiceProvider serviceProvider, 
            ILogger<OverlayManager> logger,
            IWindowManager windowManager,
            IHeroDetectionService heroDetectionService,
            ICardDetectionService cardDetectionService)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _windowManager = windowManager;
            _heroDetectionService = heroDetectionService;
            _cardDetectionService = cardDetectionService;
        }

        public bool Initialize()
        {
            try
            {
                // Subscribe to window manager events
                _windowManager.MinimizedStateChanged += OnMinimizedStateChanged;
                
                // Check if Hearthstone is running first
                // Use process check first (more reliable), then try window
                bool processRunning = Helpers.Win32Helper.IsHearthstoneProcessRunning();
                var hearthstoneHandle = Helpers.Win32Helper.FindHearthstoneWindow();
                
                if (!processRunning)
                {
                    _logger.LogInformation("Hearthstone process not found. Deferring initialization to BootstrapService...");
                    // Don't start our own watcher - BootstrapService will call OnHearthstoneDetected()
                    return false; // Initialization incomplete
                }
                
                // Process is running, but window might not be available yet (Squirrel context)
                if (hearthstoneHandle == IntPtr.Zero)
                {
                    _logger.LogWarning("Hearthstone process found but window not available - proceeding anyway");
                }

                // Create overlays FIRST so they can subscribe to events
                CreateAndShowOverlays();
                
                // Start hero detection service AFTER overlays are created
                _heroDetectionService.StartDetection();
                _logger.LogInformation("Hero detection service started");
                
                // Start card detection service
                _cardDetectionService.StartDetection();
                _logger.LogInformation("Card detection service started");
                
                // Check if we're in a draft to determine initial state
                CheckInitialDraftState();
                
                // Force an immediate check for hero options after everything is initialized
                _heroDetectionService.CheckForHeroOptions();

                _logger.LogInformation("OverlayManager initialized");
                return true; // Initialization complete
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing OverlayManager");
                return false; // Initialization failed
            }
        }

        private void CreateAndShowOverlays()
        {
            try
            {
                var startTime = DateTime.Now;
                _logger.LogInformation("=== Creating Overlays ===");
                
                // Create and register chat overlay
                if (_chatOverlay == null)
                {
                    _logger.LogInformation($"Creating ChatOverlay... (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                    _chatOverlay = _serviceProvider.GetRequiredService<ChatOverlay>();
                    // MinimizeRequested removed - overlay manages its own visibility
                    _chatOverlay.Closed += OnOverlayClosed;
                    
                    // Register with WindowManager
                    _windowManager.RegisterWindow("chat_overlay", _chatOverlay, WindowType.MainOverlay);
                    _logger.LogInformation($"ChatOverlay created and registered (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                }

                // Create and register score overlay
                if (_scoreOverlay == null)
                {
                    _scoreOverlay = _serviceProvider.GetRequiredService<ScoreOverlay>();
                    _scoreOverlay.Closed += (s, e) => 
                    {
                        _windowManager.UnregisterWindow("score_overlay");
                        _scoreOverlay = null;
                    };
                    
                    // Register with WindowManager - MainOverlay type since it's critical UI
                    _windowManager.RegisterWindow("score_overlay", _scoreOverlay, WindowType.MainOverlay);
                }

                // Create and register hero winrate overlay
                if (_heroWinrateOverlay == null)
                {
                    _heroWinrateOverlay = _serviceProvider.GetRequiredService<HeroWinrateOverlay>();
                    _heroWinrateOverlay.Closed += (s, e) => 
                    {
                        _windowManager.UnregisterWindow("hero_winrate_overlay");
                        _heroWinrateOverlay = null;
                    };
                    
                    // Register with WindowManager - MainOverlay type since it shows during hero selection
                    _windowManager.RegisterWindow("hero_winrate_overlay", _heroWinrateOverlay, WindowType.MainOverlay);
                    
                    _logger.LogInformation("HeroWinrateOverlay created and registered");
                }

                // Create and register interaction overlay
                if (_interactionOverlay == null)
                {
                    _interactionOverlay = _serviceProvider.GetRequiredService<InteractionOverlay>();
                    _interactionOverlay.Closed += (s, e) => 
                    {
                        _windowManager.UnregisterWindow("interaction_overlay");
                        _interactionOverlay = null;
                    };
                    
                    // Register with WindowManager - MainOverlay type for user interaction
                    _windowManager.RegisterWindow("interaction_overlay", _interactionOverlay, WindowType.MainOverlay);
                    
                    _logger.LogInformation("InteractionOverlay created and registered");
                }

                // Create and register coverage overlay
                if (_coverageOverlay == null)
                {
                    _logger.LogInformation("Creating CoverageOverlay...");
                    _coverageOverlay = _serviceProvider.GetRequiredService<CoverageOverlay>();
                    _logger.LogInformation($"CoverageOverlay instance created: {_coverageOverlay != null}");
                    
                    _coverageOverlay.Closed += (s, e) => 
                    {
                        _logger.LogInformation("CoverageOverlay closed by user");
                        _windowManager.UnregisterWindow("coverage_overlay");
                        _coverageOverlay = null;
                    };
                    
                    // Register with WindowManager - MainOverlay type
                    _windowManager.RegisterWindow("coverage_overlay", _coverageOverlay, WindowType.MainOverlay);
                    
                    _logger.LogInformation($"CoverageOverlay registered with WindowManager - Window size: {_coverageOverlay.Width}x{_coverageOverlay.Height}");
                }
                else
                {
                    _logger.LogDebug("CoverageOverlay already exists, skipping creation");
                }

                // Create and register deck tracker overlay
                if (_deckTrackerOverlay == null)
                {
                    _logger.LogInformation("Creating DeckTrackerOverlay...");
                    _deckTrackerOverlay = _serviceProvider.GetRequiredService<DeckTrackerOverlay>();
                    _logger.LogInformation($"DeckTrackerOverlay instance created: {_deckTrackerOverlay != null}");
                    
                    _deckTrackerOverlay.Closed += (s, e) => 
                    {
                        _logger.LogInformation("DeckTrackerOverlay closed by user");
                        _windowManager.UnregisterWindow("deck_tracker_overlay");
                        _deckTrackerOverlay = null;
                    };
                    
                    // Register with WindowManager - position to right of Hearthstone deck
                    _windowManager.RegisterWindow("deck_tracker_overlay", _deckTrackerOverlay, WindowType.MainOverlay);
                    
                    _logger.LogInformation($"DeckTrackerOverlay registered with WindowManager - Window size: {_deckTrackerOverlay.Width}x{_deckTrackerOverlay.Height}");
                }
                else
                {
                    _logger.LogDebug("DeckTrackerOverlay already exists, skipping creation");
                }

                // Load saved positions for draggable windows
                _windowManager.LoadSavedPositions();
                
                // Overlays start hidden - they will only show when triggered by actual events
                // Do NOT call ShowAllWindows() on startup - overlays should start hidden
                
                _logger.LogInformation("Overlays created (hidden by default), saved positions loaded");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating overlays");
            }
        }



        private void OnMinimizedStateChanged(object sender, bool isMinimized)
        {
            // Keep this handler for future minimize features
            // Currently no action needed since FloatingIcon is removed
            _logger.LogDebug("Minimize state changed to: {IsMinimized}", isMinimized);
        }

        private void OnMinimizeRequested(object sender, EventArgs e)
        {
            _logger.LogInformation("ChatOverlay minimize requested");
            _windowManager.SetWindowMinimized("chat_overlay", true);
            SaveMinimizedState(true);
        }


        private void OnOverlayClosed(object sender, EventArgs e)
        {
            // When overlay is closed, minimize instead
            _windowManager.SetMinimized(true);
        }

        private void SaveMinimizedState(bool isMinimized)
        {
            // TODO: Implement settings persistence
            _logger.LogDebug($"Would save minimized state: {isMinimized}");
        }

        private void CheckInitialDraftState()
        {
            try
            {
                // Check if we have an active draft by looking for:
                // 1. Existing deck with cards (mid-draft)
                // 2. Card options available (at a pick)
                // Note: Hero selection is handled separately by HeroDetectionService
                
                // Use the SHARED MindVision instance through CardDetectionService
                // Creating a new RealTimeArenaMonitor here would create a conflicting MindVision instance
                // Skip this check for now - the services will handle initial state when they start
                _windowManager.SetMinimized(true); // Start minimized by default
                _logger.LogInformation("Starting minimized - services will detect draft state");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not determine initial draft state, starting as icon");
                _windowManager.SetMinimized(true); // Default to icon if we can't determine
            }
        }

        /// <summary>
        /// Called when Hearthstone is detected after initial startup
        /// Completes the deferred initialization
        /// </summary>
        public void OnHearthstoneDetected()
        {
            // Stop the old watcher if it's still running
            if (_hearthstoneWatcher != null)
            {
                _hearthstoneWatcher.Stop();
                _hearthstoneWatcher = null;
            }
            
            // Check if we've already created overlays
            if (_chatOverlay != null)
            {
                _logger.LogDebug("Overlays already created, skipping re-initialization");
                return;
            }
            
            _logger.LogInformation("Hearthstone detected! Completing deferred initialization...");
            
            // Create overlays FIRST so they can subscribe to events
            CreateAndShowOverlays();
            
            // Start hero detection service AFTER overlays are created
            _heroDetectionService.StartDetection();
            _logger.LogInformation("Hero detection service started");
            
            // Start card detection service now that Hearthstone is available
            _cardDetectionService.StartDetection();
            _logger.LogInformation("Card detection service started");
            
            // Check if we're in a draft to determine initial state
            CheckInitialDraftState();
            
            // Force an immediate check for hero options after everything is initialized
            _heroDetectionService.CheckForHeroOptions();
            
            _logger.LogInformation("Deferred initialization complete");
        }
        
        private void StartHearthstoneWatcher()
        {
            _hearthstoneWatcher = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(2) // Check every 2 seconds
            };
            
            _hearthstoneWatcher.Tick += (sender, e) =>
            {
                var hearthstoneHandle = Helpers.Win32Helper.FindHearthstoneWindow();
                if (hearthstoneHandle != IntPtr.Zero)
                {
                    _logger.LogInformation("Hearthstone detected! Initializing overlay...");
                    _hearthstoneWatcher.Stop();
                    _hearthstoneWatcher = null;
                    
                    // Now complete the initialization
                    OnHearthstoneDetected();
                }
            };
            
            _hearthstoneWatcher.Start();
        }

        
        public void Shutdown()
        {
            try
            {
                _hearthstoneWatcher?.Stop();
                
                // Unregister windows
                _windowManager.UnregisterWindow("chat_overlay");
                
                // Close windows
                _chatOverlay?.Close();
                
                _logger.LogInformation("OverlayManager shutdown");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during OverlayManager shutdown");
            }
        }
    }
}