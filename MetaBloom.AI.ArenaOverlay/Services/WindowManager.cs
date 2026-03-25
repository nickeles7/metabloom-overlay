using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using HackF5.UnitySpy.HearthstoneLib;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Application = System.Windows.Application;
using Point = System.Windows.Point;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    // Drag state tracking for windows
    internal class DragState
    {
        public bool IsDragging { get; set; }
        public Point ClickPosition { get; set; }
        public Point OriginalWindowPosition { get; set; }
        public bool HasMoved { get; set; }
    }
    
    /// <summary>
    /// Centralized window manager that coordinates all overlay windows
    /// </summary>
    public class WindowManager : IWindowManager, IDisposable
    {
        private readonly ILogger<WindowManager> _logger;
        private readonly IEventBus _eventBus;
        private readonly IZOrderService _zOrderService;
        private readonly IMindVisionService _mindVisionService;
        // REMOVED: IUnityObjectTracker - moved HasThreeActiveHeroes logic directly into this class
        private readonly Dictionary<string, RegisteredWindow> _windows;
        private readonly DispatcherTimer _updateTimer;
        private readonly Win32Helper.WinEventDelegate _winEventProc;
        
        private IntPtr _hearthstoneHandle;
        private IntPtr _hook;
        private GameState _currentGameState;
        private bool _isMinimized;
        private bool? _lastHearthstoneForeground;
        private bool? _lastHearthstoneMinimized;
        private readonly Dictionary<string, DateTime> _lastFallbackWarningTime = new Dictionary<string, DateTime>();
        private const int FALLBACK_WARNING_THROTTLE_SECONDS = 30; // Only log fallback warning once per 30 seconds per window
        private int _activeHighlightIndex = -1; // Track which highlight is currently active
        private readonly Dictionary<string, bool> _lastWindowStates = new Dictionary<string, bool>(); // Track last known states
        private readonly Dictionary<string, bool> _windowMinimizedStates = new Dictionary<string, bool>(); // Track individual window minimize states
        private readonly Dictionary<string, DragState> _dragStates = new Dictionary<string, DragState>(); // Track dragging state for windows
        private HackF5.UnitySpy.HearthstoneLib.DraftSlotType? _lastDraftStep = null; // Track previous draft step for transitions
        private bool _lastHasThreeHeroes = false; // Track last hero detection state to avoid log spam
        private readonly List<string> _windowsVisibleBeforeMinimize = new List<string>(); // Track which windows were visible before Hearthstone was minimized
        private IntPtr _minimizeEventHook; // Hook for minimize/restore events
        private Win32Helper.WinEventDelegate _minimizeEventProc; // Delegate for minimize events
        private int _lastArenaClientState = -1; // Track arena lobby vs draft screen state transitions
        private DateTime _lastArenaClientStateChange = DateTime.MinValue; // Track when arena state changed
        private const int ARENA_STATE_TRANSITION_GRACE_MS = 1500; // 1.5 second grace period for lobby->draft transitions
        private readonly HashSet<string> _pendingShowRequests = new HashSet<string>(); // Queue for overlays waiting for draft state
        private readonly HashSet<string> _overlaysHiddenByLobby = new HashSet<string>(); // Track overlays we hid when entering lobby
        
        public event EventHandler<bool> MinimizedStateChanged;

        public WindowManager(
            ILogger<WindowManager> logger,
            IEventBus eventBus,
            IZOrderService zOrderService,
            IMindVisionService mindVisionService)
        {
            _logger = logger;
            _eventBus = eventBus;
            _zOrderService = zOrderService;
            _mindVisionService = mindVisionService;
            _windows = new Dictionary<string, RegisteredWindow>();
            _currentGameState = GameState.Unknown;
            
            
            // Setup WinEvent hook for efficient tracking
            _winEventProc = new Win32Helper.WinEventDelegate(WinEventProc);
            _hook = Win32Helper.SetupWindowEventHook(_winEventProc);
            
            // Setup minimize event hook for instant detection
            _minimizeEventProc = new Win32Helper.WinEventDelegate(MinimizeEventProc);
            _minimizeEventHook = Win32Helper.SetupMinimizeEventHook(_minimizeEventProc);
            _logger.LogInformation("Minimize event hook established: {Hook}", _minimizeEventHook != IntPtr.Zero ? "Success" : "Failed");
            
            // Single update timer for other checks (reduced frequency)
            _updateTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500) // Reduced to 2 FPS for other checks
            };
            _updateTimer.Tick += OnUpdateTimerTick;
            _updateTimer.Start();
            
            // Subscribe to game state events
            SubscribeToEvents();
            
            // Subscribe to scene changes from MindVisionService
            _mindVisionService.SceneChanged += OnSceneChanged;
            
            // Subscribe to draft state changes to handle transitions within DRAFT scene
            _mindVisionService.DraftStateChanged += OnDraftStateChanged;
            
            // Subscribe to display settings changes for monitor configuration changes
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            
            _logger.LogInformation("WindowManager initialized with MindVisionService scene monitoring and display change detection");
        }

        #region Window Registration

        public void RegisterWindow(string windowId, Window window, WindowType type, WindowConfig config = null)
        {
            if (_windows.ContainsKey(windowId))
            {
                _logger.LogWarning("Window {WindowId} already registered", windowId);
                return;
            }
            
            // Special config for interaction_overlay
            if (config == null && windowId == "interaction_overlay")
            {
                config = GetInteractionOverlayConfig();
            }
            
            // Special config for coverage_overlay
            if (config == null && windowId == "coverage_overlay")
            {
                config = GetCoverageOverlayConfig();
            }
            
            // Special config for deck_tracker_overlay
            if (config == null && windowId == "deck_tracker_overlay")
            {
                config = GetDeckTrackerOverlayConfig();
            }
            
            var registeredWindow = new RegisteredWindow
            {
                Id = windowId,
                Window = window,
                Type = type,
                Config = config ?? GetDefaultConfig(type),
                RegisteredAt = DateTime.Now,
                IsVisible = false
            };
            
            _windows[windowId] = registeredWindow;
            
            // Apply initial configuration
            ApplyWindowConfig(registeredWindow);
            
            // Enable dragging if configured
            if (registeredWindow.Config.IsDraggable)
            {
                EnableDragging(windowId);
            }
            
            // Update z-order service
            _zOrderService.SetWindowOrder(_windows);
            
            _logger.LogInformation("Registered window {WindowId} of type {Type}", windowId, type);
        }

        public void UnregisterWindow(string windowId)
        {
            if (_windows.TryGetValue(windowId, out var window))
            {
                _windows.Remove(windowId);
                _zOrderService.SetWindowOrder(_windows);
                _logger.LogInformation("Unregistered window {WindowId}", windowId);
            }
        }

        #endregion

        #region Visibility Control

        public void ShowWindow(string windowId)
        {
            if (_windows.TryGetValue(windowId, out var registeredWindow))
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    var window = registeredWindow.Window;
                    
                    // Special handling for highlight windows - preserve position
                    if (registeredWindow.Type == WindowType.Highlight && registeredWindow.Config != null)
                    {
                        UpdateWindowPosition(registeredWindow);
                    }
                    
                    // Set initial position BEFORE showing to avoid flash on wrong monitor
                    if (!window.IsVisible)
                    {
                        // Always set position before first show to ensure correct monitor
                        UpdateWindowPosition(registeredWindow);
                        window.Show();
                    }
                    
                    registeredWindow.IsVisible = true;
                    UpdateZOrder();
                });
                
                _logger.LogDebug("Showed window {WindowId}", windowId);
            }
        }

        public void HideWindow(string windowId)
        {
            if (_windows.TryGetValue(windowId, out var registeredWindow))
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    registeredWindow.Window.Hide();
                    registeredWindow.IsVisible = false;
                });
                
                _logger.LogDebug("Hid window {WindowId}", windowId);
            }
        }

        public void ShowAllWindows()
        {
            foreach (var windowId in _windows.Keys.ToList())
            {
                if (ShouldShowInCurrentState(_windows[windowId]))
                {
                    ShowWindow(windowId);
                }
            }
        }

        public void HideAllWindows()
        {
            foreach (var windowId in _windows.Keys.ToList())
            {
                HideWindow(windowId);
            }
        }

        /// <summary>
        /// Sets minimize state for floating icon feature (not related to Hearthstone minimize)
        /// </summary>
        public void SetMinimized(bool isMinimized)
        {
            if (_isMinimized != isMinimized)
            {
                _isMinimized = isMinimized;
                MinimizedStateChanged?.Invoke(this, isMinimized);
                
                // Update visibility based on minimize state
                UpdateWindowVisibility();
                
                _logger.LogInformation("Icon minimize state changed to: {IsMinimized}", isMinimized);
            }
        }
        
        public void SetWindowMinimized(string windowId, bool isMinimized)
        {
            _windowMinimizedStates[windowId] = isMinimized;
            
            if (isMinimized)
            {
                HideWindow(windowId);
                
                // Show floating icon if ANY window is minimized
                bool anyMinimized = _windowMinimizedStates.Any(kvp => kvp.Value);
                if (anyMinimized)
                {
                    MinimizedStateChanged?.Invoke(this, true);
                }
            }
            else
            {
                ShowWindow(windowId);
                
                // Hide floating icon only if NO windows are minimized
                bool anyMinimized = _windowMinimizedStates.Any(kvp => kvp.Value);
                if (!anyMinimized)
                {
                    MinimizedStateChanged?.Invoke(this, false);
                }
            }
            
            _logger.LogInformation("Window {WindowId} minimized state changed to: {IsMinimized}", windowId, isMinimized);
        }
        
        public void RestoreMinimizedWindows()
        {
            // If no windows are explicitly tracked as minimized but we're in minimized state,
            // it means we started minimized - restore all main windows
            if (_windowMinimizedStates.Count == 0 && _isMinimized)
            {
                _isMinimized = false;
                UpdateWindowVisibility();
                MinimizedStateChanged?.Invoke(this, false);
            }
            else
            {
                // Restore only windows that are actually minimized
                foreach (var kvp in _windowMinimizedStates.ToList())
                {
                    if (kvp.Value)
                    {
                        SetWindowMinimized(kvp.Key, false);
                    }
                }
            }
        }
        
        public void AnimateShowWindow(string windowId)
        {
            if (_windows.TryGetValue(windowId, out var registeredWindow))
            {
                // Skip if already visible and not at zero opacity (prevents flicker)
                if (registeredWindow.IsVisible && registeredWindow.Window.Opacity > 0.1)
                {
                    _logger.LogDebug("Window {WindowId} already visible, skipping show animation", windowId);
                    return;
                }
                
                // For draft-only overlays, verify we're actually in draft (not lobby) before showing
                if (IsDraftOnlyOverlay(windowId))
                {
                    // Check if we're actually in arena draft, not just in lobby
                    if (!IsInActualArenaDraft())
                    {
                        _logger.LogInformation("Queueing {WindowId} to show when entering draft (currently in lobby)", windowId);
                        _pendingShowRequests.Add(windowId);
                        return;
                    }
                    
                    _logger.LogInformation("Allowing {WindowId} to show - confirmed in actual arena draft", windowId);
                    _pendingShowRequests.Remove(windowId); // Remove from queue if it was there
                }
                
                Application.Current.Dispatcher.Invoke(() =>
                {
                    var window = registeredWindow.Window;
                    
                    // 1. Set position FIRST (critical for multi-monitor support)
                    UpdateWindowPosition(registeredWindow);
                    
                    // 2. Set opacity to 0 for fade-in
                    window.Opacity = 0;
                    
                    // 3. Show the window (now at correct position)
                    if (!window.IsVisible)
                    {
                        window.Show();
                    }
                    
                    // 4. Animate fade-in
                    var fadeIn = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300));
                    fadeIn.EasingFunction = new System.Windows.Media.Animation.QuadraticEase 
                    { 
                        EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut 
                    };
                    window.BeginAnimation(Window.OpacityProperty, fadeIn);
                    
                    registeredWindow.IsVisible = true;
                    UpdateZOrder();
                });
                
                _logger.LogDebug("Animated show window {WindowId}", windowId);
            }
        }
        
        public void AnimateHideWindow(string windowId)
        {
            if (_windows.TryGetValue(windowId, out var registeredWindow))
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    var window = registeredWindow.Window;
                    
                    // Animate fade-out
                    var fadeOut = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(200));
                    fadeOut.EasingFunction = new System.Windows.Media.Animation.QuadraticEase 
                    { 
                        EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn 
                    };
                    fadeOut.Completed += (s, e) => 
                    {
                        window.Hide();
                        registeredWindow.IsVisible = false;
                    };
                    window.BeginAnimation(Window.OpacityProperty, fadeOut);
                });
                
                _logger.LogDebug("Animated hide window {WindowId}", windowId);
            }
        }
        
        // SIMPLIFIED: RequestShowWindow and related complex validation removed
        // Hero winrate overlay now uses simple HasThreeActiveHeroes() check in UpdateHeroWinrateOverlay()
        // Other overlays can still use AnimateShowWindow/AnimateHideWindow directly

        #endregion

        #region State Management

        public void SetGameState(GameState state)
        {
            if (_currentGameState != state)
            {
                _currentGameState = state;
                
                // Update window visibility based on new state
                UpdateWindowVisibility();
                
                _logger.LogInformation("WindowManager.SetGameState - Game state changed to: {State}", state);
            }
        }

        public GameState GetCurrentGameState()
        {
            return _currentGameState;
        }

        #endregion

        #region Z-Order Management

        public void UpdateZOrder()
        {
            var hearthstoneHandle = Win32Helper.FindHearthstoneWindow();
            bool isForeground = hearthstoneHandle != IntPtr.Zero && Win32Helper.IsHearthstoneForeground();
            bool isMinimized = hearthstoneHandle != IntPtr.Zero && Win32Helper.IsHearthstoneMinimized();
            
            _zOrderService.UpdateAllWindowZOrder(isForeground, isMinimized);
        }

        public void BringToFront(string windowId)
        {
            _zOrderService.BringToFront(windowId, _windows);
        }

        #endregion

        #region Position Management

        public void UpdateWindowPosition(string windowId)
        {
            if (_windows.TryGetValue(windowId, out var registeredWindow))
            {
                if (registeredWindow.Type == WindowType.Highlight)
                {
                    UpdateWindowPosition(registeredWindow);
                }
                // Other window types maintain their own positions
            }
        }

        public void SaveWindowPositions()
        {
            foreach (var window in _windows.Values.Where(w => w.Config.MaintainsPosition))
            {
                window.LastX = window.Window.Left;
                window.LastY = window.Window.Top;
                window.LastWidth = window.Window.ActualWidth;
                window.LastHeight = window.Window.ActualHeight;
            }
            
            // TODO: Persist to settings
        }

        public void SetUserPositionedWindow(string windowId, bool isUserPositioned)
        {
            if (_windows.TryGetValue(windowId, out var registeredWindow))
            {
                registeredWindow.IsUserPositioned = isUserPositioned;
                
                if (isUserPositioned)
                {
                    // Store current position as the user's desired position
                    registeredWindow.DesiredPosition = new Point(
                        registeredWindow.Window.Left,
                        registeredWindow.Window.Top
                    );
                    registeredWindow.LastValidPosition = registeredWindow.DesiredPosition;
                    
                    // Save position if persistence is enabled
                    if (registeredWindow.Config.PersistPosition)
                    {
                        SaveWindowPosition(windowId, registeredWindow.DesiredPosition.Value);
                    }
                    
                    _logger.LogInformation("Window {WindowId} marked as user-positioned at ({X}, {Y})", 
                        windowId, registeredWindow.Window.Left, registeredWindow.Window.Top);
                }
                else
                {
                    _logger.LogInformation("Window {WindowId} no longer user-positioned", windowId);
                }
            }
        }
        
        #region Dragging Support
        
        public void EnableDragging(string windowId)
        {
            if (!_windows.TryGetValue(windowId, out var registeredWindow))
                return;
                
            if (!registeredWindow.Config.IsDraggable)
                return;
                
            var window = registeredWindow.Window;
            
            // Subscribe to mouse events for dragging
            window.MouseLeftButtonDown += (s, e) =>
            {
                var pos = e.GetPosition(window);
                if (pos.Y <= registeredWindow.Config.DragHandleHeight)
                {
                    // Store screen position at drag start
                    var screenPos = window.PointToScreen(pos);
                    HandleDragStart(windowId, screenPos);
                    window.CaptureMouse();
                    e.Handled = true; // Prevent event bubbling
                }
            };
            
            window.MouseMove += (s, e) =>
            {
                if (_dragStates.TryGetValue(windowId, out var state) && state.IsDragging)
                {
                    // Get current screen position
                    var currentPos = e.GetPosition(window);
                    var screenPos = window.PointToScreen(currentPos);
                    HandleDragMove(windowId, screenPos);
                    e.Handled = true; // Prevent event bubbling
                }
            };
            
            window.MouseLeftButtonUp += (s, e) =>
            {
                if (_dragStates.TryGetValue(windowId, out var state) && state.IsDragging)
                {
                    window.ReleaseMouseCapture();
                    HandleDragEnd(windowId);
                    e.Handled = true; // Prevent event bubbling
                }
            };
            
            _logger.LogDebug("Enabled dragging for window {WindowId}", windowId);
        }
        
        public void HandleDragStart(string windowId, Point screenClickPosition)
        {
            if (!_windows.TryGetValue(windowId, out var registeredWindow))
                return;
                
            var window = registeredWindow.Window;
            
            _dragStates[windowId] = new DragState
            {
                IsDragging = true,
                ClickPosition = screenClickPosition, // This is now a screen position
                OriginalWindowPosition = new Point(window.Left, window.Top),
                HasMoved = false
            };
            
            _logger.LogDebug("Started dragging window {WindowId} from ({X}, {Y})", 
                windowId, window.Left, window.Top);
        }
        
        public void HandleDragMove(string windowId, Point currentScreenPosition)
        {
            if (!_windows.TryGetValue(windowId, out var registeredWindow))
                return;
                
            if (!_dragStates.TryGetValue(windowId, out var state) || !state.IsDragging)
                return;
                
            var window = registeredWindow.Window;
            
            // Calculate delta in screen coordinates
            var deltaX = currentScreenPosition.X - state.ClickPosition.X;
            var deltaY = currentScreenPosition.Y - state.ClickPosition.Y;
            
            // Apply delta to the original window position
            var newLeft = state.OriginalWindowPosition.X + deltaX;
            var newTop = state.OriginalWindowPosition.Y + deltaY;
            
            // Validate position is on screen
            var newPosition = new Point(newLeft, newTop);
            if (IsPositionValidOnAnyScreen(newPosition, window))
            {
                window.Left = newLeft;
                window.Top = newTop;
                state.HasMoved = true;
                
                // Update position tracking
                registeredWindow.DesiredPosition = newPosition;
                registeredWindow.LastValidPosition = newPosition;
            }
        }
        
        public void HandleDragEnd(string windowId)
        {
            if (!_windows.TryGetValue(windowId, out var registeredWindow))
                return;
                
            if (!_dragStates.TryGetValue(windowId, out var state))
                return;
                
            state.IsDragging = false;
            
            if (state.HasMoved)
            {
                // Mark as user positioned
                SetUserPositionedWindow(windowId, true);
                
                _logger.LogInformation("Window {WindowId} dragged to new position ({X}, {Y})", 
                    windowId, registeredWindow.Window.Left, registeredWindow.Window.Top);
            }
            
            _dragStates.Remove(windowId);
        }
        
        #endregion
        
        #region Position Persistence
        
        private void SaveWindowPosition(string windowId, Point position)
        {
            try
            {
                // Create settings directory if it doesn't exist
                var settingsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Settings");
                if (!Directory.Exists(settingsDir))
                {
                    Directory.CreateDirectory(settingsDir);
                }
                
                var settingsFile = Path.Combine(settingsDir, "window_positions.json");
                
                // Load existing positions
                var positions = new Dictionary<string, Point>();
                if (File.Exists(settingsFile))
                {
                    var json = File.ReadAllText(settingsFile);
                    var saved = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, double[]>>(json);
                    if (saved != null)
                    {
                        foreach (var kvp in saved)
                        {
                            positions[kvp.Key] = new Point(kvp.Value[0], kvp.Value[1]);
                        }
                    }
                }
                
                // Update position
                positions[windowId] = position;
                
                // Convert to serializable format
                var toSave = positions.ToDictionary(
                    kvp => kvp.Key,
                    kvp => new[] { kvp.Value.X, kvp.Value.Y }
                );
                
                // Save to file
                var newJson = System.Text.Json.JsonSerializer.Serialize(toSave, new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true
                });
                File.WriteAllText(settingsFile, newJson);
                
                _logger.LogDebug("Saved position for window {WindowId}: ({X}, {Y})", 
                    windowId, position.X, position.Y);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save window position for {WindowId}", windowId);
            }
        }
        
        public void LoadSavedPositions()
        {
            try
            {
                var settingsFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Settings", "window_positions.json");
                if (!File.Exists(settingsFile))
                    return;
                    
                var json = File.ReadAllText(settingsFile);
                var saved = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, double[]>>(json);
                
                if (saved != null)
                {
                    foreach (var kvp in saved)
                    {
                        if (_windows.TryGetValue(kvp.Key, out var registeredWindow) && 
                            registeredWindow.Config.PersistPosition)
                        {
                            var position = new Point(kvp.Value[0], kvp.Value[1]);
                            
                            // Validate position is still valid
                            if (IsPositionValidOnAnyScreen(position, registeredWindow.Window))
                            {
                                registeredWindow.DesiredPosition = position;
                                registeredWindow.LastValidPosition = position;
                                registeredWindow.IsUserPositioned = true;
                                
                                // Apply position
                                registeredWindow.Window.Left = position.X;
                                registeredWindow.Window.Top = position.Y;
                                
                                _logger.LogInformation("Loaded saved position for window {WindowId}: ({X}, {Y})", 
                                    kvp.Key, position.X, position.Y);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load saved window positions");
            }
        }
        
        #endregion

        #endregion

        #region Private Methods

        private void SubscribeToEvents()
        {
            // Subscribe to card detection events to detect draft state
            _eventBus.Subscribe<CardsDetectedEvent>(evt =>
            {
                SetGameState(GameState.DraftInProgress);
                
                // Hide hero winrate overlay when cards are detected (hero selection is complete)
                if (_windows.ContainsKey("hero_winrate_overlay") && _windows["hero_winrate_overlay"].IsVisible)
                {
                    _logger.LogInformation("Cards detected - hiding hero winrate overlay (hero selection complete)");
                    AnimateHideWindow("hero_winrate_overlay");
                }
            });
            
            // Subscribe to user picked card event  
            _eventBus.Subscribe<UserPickedCardEvent>(evt =>
            {
                // Clear active highlight when user picks a card
                _activeHighlightIndex = -1;
                _logger.LogDebug("User picked card - clearing active highlight");
                
                // Still in draft after picking
                SetGameState(GameState.DraftInProgress);
            });
            
            // Subscribe to highlight events to manage highlight windows
            _eventBus.Subscribe<HighlightCardEvent>(evt =>
            {
                var windowId = $"highlight_{evt.CardIndex}";
                
                if (evt.ShowGlow)
                {
                    // ATOMIC UPDATE: Set active index BEFORE any other operations to prevent race conditions
                    _activeHighlightIndex = evt.CardIndex;
                    _logger.LogDebug("Setting active highlight index to: {Index}", _activeHighlightIndex);
                    
                    // Hide all other highlights first to ensure only one is active
                    for (int i = 0; i < 3; i++)
                    {
                        if (i != evt.CardIndex)
                        {
                            HideWindow($"highlight_{i}");
                        }
                    }
                    
                    // Create highlight window if it doesn't exist
                    if (!_windows.ContainsKey(windowId))
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            var highlightWindow = CreateHighlightWindow(evt.CardIndex, evt.Score);
                            RegisterWindow(windowId, highlightWindow, WindowType.Highlight, 
                                GetHighlightConfig(evt.CardIndex));
                        });
                    }
                    
                    // Force position update before showing
                    if (_windows.TryGetValue(windowId, out var registeredWindow))
                    {
                        UpdateWindowPosition(registeredWindow);
                    }
                    
                    ShowWindow(windowId);
                    _logger.LogDebug("Highlight window {WindowId} shown for card index {Index}", windowId, evt.CardIndex);
                }
                else
                {
                    HideWindow(windowId);
                    if (evt.CardIndex == _activeHighlightIndex)
                    {
                        _activeHighlightIndex = -1;
                        _logger.LogDebug("Clearing active highlight index");
                    }
                }
            });
        }
        
        private void OnSceneChanged(object sender, SceneChangedEventArgs e)
        {
            _logger.LogInformation("Scene changed from {Old} to {New}", e.OldScene, e.NewScene);
            
            // Check if we're leaving draft mode
            if (e.OldScene == HackF5.UnitySpy.HearthstoneLib.SceneModeEnum.DRAFT)
            {
                _logger.LogInformation("Left draft mode - cleaning up all overlays");
                
                // Hide all draft-related overlays
                HideAllDraftOverlays();
                
                // Publish event for other components to know draft ended
                _eventBus.Publish(new DraftExitedEvent
                {
                    TotalPicks = 0, // TODO: Get actual pick count from somewhere
                    Completed = false // Assumed abandoned since we left draft
                });
                
                // Update game state
                SetGameState(GameState.Menu);
            }
        }
        
        private void OnDraftStateChanged(object sender, DraftStateChangedEventArgs e)
        {
            // SIMPLIFIED: Hero winrate overlay visibility is now handled by UpdateHeroWinrateOverlay()
            // which checks HasThreeActiveHeroes() every update cycle
            _logger.LogDebug("Draft state changed from {Old} to {New}", _lastDraftStep, e.CurrentStep);
            _lastDraftStep = e.CurrentStep;
        }
        
        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            _logger.LogInformation("Display settings changed - revalidating all window positions");
            
            // Mark all window positions as invalid
            foreach (var window in _windows.Values)
            {
                window.PositionValid = false;
            }
            
            // Reposition all visible windows
            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                foreach (var window in _windows.Values.Where(w => w.IsVisible))
                {
                    UpdateWindowPosition(window, force: true);
                    _logger.LogDebug("Repositioned {WindowId} after display change", window.Id);
                }
            });
        }
        
        private void HideAllDraftOverlays()
        {
            var draftOverlays = new[] { "chat_overlay", "score_overlay", "hero_winrate_overlay" };
            
            _logger.LogDebug("Hiding all draft overlays: {Overlays}", string.Join(", ", draftOverlays));
            
            foreach (var overlayId in draftOverlays)
            {
                if (_windows.ContainsKey(overlayId))
                {
                    AnimateHideWindow(overlayId);
                }
            }
            
            // Also hide all highlight windows
            for (int i = 0; i < 3; i++)
            {
                var highlightId = $"highlight_{i}";
                if (_windows.ContainsKey(highlightId))
                {
                    HideWindow(highlightId);
                }
            }
            
            // Clear active highlight
            _activeHighlightIndex = -1;
        }

        private WindowConfig GetInteractionOverlayConfig()
        {
            return new WindowConfig
            {
                ShowInTaskbar = false,
                AllowsTransparency = true,
                IsClickThrough = false,
                MaintainsPosition = true,
                ShowInAllStates = false,
                ZOrderPriority = 3, // Higher priority than other overlays
                ZOrderBehavior = ZOrderBehavior.FollowHearthstone,
                IsDraggable = true,
                PersistPosition = true,
                DragHandleHeight = 20 // Top 20 pixels act as drag handle
            };
        }
        
        private WindowConfig GetCoverageOverlayConfig()
        {
            return new WindowConfig
            {
                ShowInTaskbar = false,
                AllowsTransparency = true,
                IsClickThrough = false,
                MaintainsPosition = true,
                ShowInAllStates = false,
                ZOrderPriority = 2,
                ZOrderBehavior = ZOrderBehavior.FollowHearthstone,
                IsDraggable = true,
                PersistPosition = true,
                DragHandleHeight = 30 // Top 30px covers the title area with status indicators
            };
        }
        
        private WindowConfig GetDeckTrackerOverlayConfig()
        {
            return new WindowConfig
            {
                ShowInTaskbar = false,
                AllowsTransparency = true,
                IsClickThrough = false,
                MaintainsPosition = true,
                ShowInAllStates = false,
                ZOrderPriority = 2,
                ZOrderBehavior = ZOrderBehavior.FollowHearthstone,
                IsDraggable = true,
                PersistPosition = true,
                DragHandleHeight = 40 // Top 40px matches the invisible drag handle Rectangle
            };
        }
        
        private WindowConfig GetDefaultConfig(WindowType type)
        {
            switch (type)
            {
                case WindowType.MainOverlay:
                    return new WindowConfig
                    {
                        ShowInTaskbar = false,
                        AllowsTransparency = true,
                        IsClickThrough = false,
                        MaintainsPosition = true,
                        ShowInAllStates = false,
                        ZOrderPriority = 2,
                        ZOrderBehavior = ZOrderBehavior.FollowHearthstone // ChatOverlay, ScoreOverlay follow HS
                    };
                    
                case WindowType.SecondaryOverlay:
                    return new WindowConfig
                    {
                        ShowInTaskbar = false,
                        AllowsTransparency = true,
                        IsClickThrough = false,
                        MaintainsPosition = true,
                        ShowInAllStates = false,
                        ZOrderPriority = 1,
                        ZOrderBehavior = ZOrderBehavior.FollowHearthstone // Secondary overlays follow HS
                    };
                    
                case WindowType.Highlight:
                    return new WindowConfig
                    {
                        ShowInTaskbar = false,
                        AllowsTransparency = true,
                        IsClickThrough = true,
                        MaintainsPosition = false,
                        ShowInAllStates = false,
                        ZOrderPriority = 3, // Highest priority
                        ZOrderBehavior = ZOrderBehavior.FollowHearthstone // Card highlights follow HS
                    };
                    
                default:
                    return new WindowConfig();
            }
        }

        private WindowConfig GetHighlightConfig(int cardIndex)
        {
            var config = GetDefaultConfig(WindowType.Highlight);
            
            // Set relative positions based on card index
            config.RelativeY = 0.21; // 21% from top
            config.RelativeWidth = 0.115; // 11.5% width
            config.RelativeHeight = 0.31; // 31% height
            
            // X position based on card index
            switch (cardIndex)
            {
                case 0: // Left card
                    config.RelativeX = 0.225; // 22.5%
                    break;
                case 1: // Center card
                    config.RelativeX = 0.36; // 36%
                    break;
                case 2: // Right card
                    config.RelativeX = 0.495; // 49.5%
                    break;
            }
            
            return config;
        }

        private void ApplyWindowConfig(RegisteredWindow registeredWindow)
        {
            var window = registeredWindow.Window;
            var config = registeredWindow.Config;
            
            window.ShowInTaskbar = config.ShowInTaskbar;
            window.AllowsTransparency = config.AllowsTransparency;
            
            if (config.IsClickThrough)
            {
                Win32Helper.MakeClickThrough(window, true);
            }
        }

        private bool ShouldShowInCurrentState(RegisteredWindow window)
        {
            // Check individual window minimize state first
            if (_windowMinimizedStates.ContainsKey(window.Id) && _windowMinimizedStates[window.Id])
            {
                return false; // Window is individually minimized
            }
            
            // Hero winrate overlay is special - it shows during hero selection regardless of minimize state
            // It's controlled entirely by HeroDetectionService events
            if (window.Id == "hero_winrate_overlay")
            {
                // Let it through - its visibility is managed by HeroWinrateViewModel
                // Don't auto-show it - HeroWinrateViewModel will call AnimateShowWindow when needed
                return false;
            }
            
            // If all windows minimized, don't show any overlays
            if (_isMinimized)
            {
                return false;
            }
            
            // If window shows in all states, always show
            if (window.Config.ShowInAllStates)
            {
                return true;
            }
            
            // Otherwise, check game state
            switch (_currentGameState)
            {
                case GameState.DraftInProgress:
                    // Show only main overlay during draft (NOT deck tracker)
                    if (window.Type == WindowType.Highlight)
                    {
                        // Only show the specific highlight that's active
                        bool isActiveHighlight = window.Id == $"highlight_{_activeHighlightIndex}";
                        // Only log at debug level to avoid spam
                        _logger.LogDebug("ShouldShowInCurrentState - DraftInProgress: Highlight window {Id} active={Active}", 
                            window.Id, isActiveHighlight);
                        return isActiveHighlight;
                    }
                    bool showInDraft = window.Type == WindowType.MainOverlay;
                    // Only log at debug level to avoid spam
                    _logger.LogDebug("ShouldShowInCurrentState - DraftInProgress: Window {Type} should show = {Show}", window.Type, showInDraft);
                    return showInDraft;
                    
                case GameState.GameInProgress:
                    // Don't show overlays during actual gameplay - only deck tracking
                    return false;
                    
                case GameState.Menu:
                case GameState.Arena:
                    // Don't show overlays in menu/arena - they should only appear during draft
                    return false;
                    
                default:
                    return false;
            }
        }

        private void UpdateWindowVisibility()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                foreach (var window in _windows.Values.ToList())
                {
                    bool shouldShow = ShouldShowInCurrentState(window);
                    
                    // Check if state actually changed
                    bool lastState = _lastWindowStates.ContainsKey(window.Id) ? _lastWindowStates[window.Id] : false;
                    bool stateChanged = shouldShow != lastState;
                    
                    if (stateChanged)
                    {
                        _logger.LogDebug("Window {WindowId} ({Type}) state changed: {OldState} -> {NewState}", 
                            window.Id, window.Type, lastState, shouldShow);
                        _lastWindowStates[window.Id] = shouldShow;
                    }
                    
                    // Only update if the desired state differs from actual visibility
                    if (shouldShow && !window.IsVisible)
                    {
                        ShowWindow(window.Id);
                    }
                    else if (!shouldShow && window.IsVisible)
                    {
                        HideWindow(window.Id);
                    }
                }
            });
        }

        /// <summary>
        /// Unified method to update window position with fallback logic
        /// </summary>
        private void UpdateWindowPosition(RegisteredWindow registeredWindow, bool force = false)
        {
            if (registeredWindow == null || registeredWindow.Window == null) return;
            
            var window = registeredWindow.Window;
            Point? desiredPosition = null;
            
            // Skip repositioning if window is currently being dragged
            if (_dragStates.TryGetValue(registeredWindow.Id, out var dragState) && dragState.IsDragging)
            {
                return; // Don't interfere with active dragging
            }
            
            // Skip repositioning if user has manually positioned this window
            if (registeredWindow.IsUserPositioned && !force)
            {
                // Keep user's position but validate it's still on-screen
                desiredPosition = new Point(window.Left, window.Top);
                if (!IsPositionValidOnAnyScreen(desiredPosition.Value, window))
                {
                    desiredPosition = GetNearestValidPosition(desiredPosition.Value, window);
                    _logger.LogDebug("Adjusted user-positioned window {WindowId} to keep on-screen", registeredWindow.Id);
                }
                return;
            }
            
            // Try to calculate position based on Hearthstone
            var hearthstoneHandle = Win32Helper.FindHearthstoneWindow();
            
            if (hearthstoneHandle != IntPtr.Zero)
            {
                var hsRect = Win32Helper.GetWindowClientRect(hearthstoneHandle);
                
                if (hsRect.Width > 0 && hsRect.Height > 0)
                {
                    // Calculate position based on window type and configuration
                    desiredPosition = CalculatePositionRelativeToHearthstone(registeredWindow, hsRect);
                    
                    // Track which monitor Hearthstone is on
                    var hsScreen = Screen.FromHandle(hearthstoneHandle);
                    registeredWindow.TargetMonitorIndex = Array.IndexOf(Screen.AllScreens, hsScreen);
                    registeredWindow.LastHearthstoneHandle = hearthstoneHandle;
                }
            }
            
            // If we couldn't calculate position from Hearthstone, use fallback
            if (!desiredPosition.HasValue)
            {
                desiredPosition = GetFallbackPosition(registeredWindow);
                
                // Throttle the warning to avoid log spam
                var now = DateTime.Now;
                if (!_lastFallbackWarningTime.ContainsKey(registeredWindow.Id) || 
                    (now - _lastFallbackWarningTime[registeredWindow.Id]).TotalSeconds >= FALLBACK_WARNING_THROTTLE_SECONDS)
                {
                    _logger.LogWarning("Using fallback position for {WindowId} - Hearthstone not found or invalid", registeredWindow.Id);
                    _lastFallbackWarningTime[registeredWindow.Id] = now;
                }
            }
            
            // Validate position is on-screen
            if (!IsPositionValidOnAnyScreen(desiredPosition.Value, window))
            {
                desiredPosition = GetNearestValidPosition(desiredPosition.Value, window);
                _logger.LogDebug("Adjusted position for {WindowId} to keep on-screen", registeredWindow.Id);
            }
            
            // Apply position (must be on UI thread)
            Application.Current.Dispatcher.Invoke(() =>
            {
                // Special handling for different window types
                if (hearthstoneHandle != IntPtr.Zero)
                {
                    var hsRect = Win32Helper.GetWindowClientRect(hearthstoneHandle);
                    
                    if (registeredWindow.Type == WindowType.Highlight && registeredWindow.Config != null)
                    {
                        // Highlights may also resize
                        ApplyHighlightDimensions(registeredWindow, hsRect);
                    }
                    else if (registeredWindow.Id == "score_overlay" && hsRect.Width > 0)
                    {
                        // ScoreOverlay spans full width
                        window.Width = hsRect.Width;
                    }
                    else if (registeredWindow.Id == "hero_winrate_overlay" && hsRect.Width > 0)
                    {
                        // HeroWinrateOverlay also spans full width for proper text positioning
                        window.Width = hsRect.Width;
                        window.Height = hsRect.Height * 0.1;  // 10% of Hearthstone height
                    }
                }
                
                window.Left = desiredPosition.Value.X;
                window.Top = desiredPosition.Value.Y;
            });
            
            // Check if position actually changed (with small tolerance for floating point)
            const double tolerance = 1.0;
            bool positionChanged = Math.Abs(desiredPosition.Value.X - registeredWindow.LastX) > tolerance ||
                                 Math.Abs(desiredPosition.Value.Y - registeredWindow.LastY) > tolerance;
            
            // Update state tracking
            registeredWindow.DesiredPosition = desiredPosition;
            registeredWindow.LastValidPosition = desiredPosition;
            registeredWindow.PositionValid = true;
            
            // Log only if position actually changed
            if (positionChanged)
            {
                _logger.LogDebug("Window {WindowId} ({Type}) moved: ({OldX:F1}, {OldY:F1}) -> ({NewX:F1}, {NewY:F1})", 
                    registeredWindow.Id, registeredWindow.Type, 
                    registeredWindow.LastX, registeredWindow.LastY,
                    desiredPosition.Value.X, desiredPosition.Value.Y);
                
                // Update last known position
                registeredWindow.LastX = desiredPosition.Value.X;
                registeredWindow.LastY = desiredPosition.Value.Y;
            }
        }
        
        /// <summary>
        /// Calculate position relative to Hearthstone window based on window type
        /// </summary>
        private Point CalculatePositionRelativeToHearthstone(RegisteredWindow registeredWindow, Win32Helper.RECT hsRect)
        {
            var window = registeredWindow.Window;
            var config = registeredWindow.Config;
            
            // For highlight windows with relative positioning in config
            if (config?.RelativeX != null && config.RelativeY != null)
            {
                return new Point(
                    hsRect.Left + (hsRect.Width * config.RelativeX.Value),
                    hsRect.Top + (hsRect.Height * config.RelativeY.Value)
                );
            }
            
            // Specific positioning by window ID
            switch (registeredWindow.Id)
            {
                case "chat_overlay":
                    return new Point(
                        hsRect.Left + (hsRect.Width * 0.5) - (window.Width * 0.5) - (hsRect.Width * 0.0815),
                        hsRect.Top + (hsRect.Height * 0.533)
                    );
                    
                case "score_overlay":
                    return new Point(
                        hsRect.Left,
                        hsRect.Top + (hsRect.Height * 0.11)
                    );
                    
                case "coverage_overlay":
                    return new Point(
                        hsRect.Left + (hsRect.Width * 0.015),
                        hsRect.Top + (hsRect.Height * 0.5) - (window.Height * 0.5)
                    );
                    
                case "deck_tracker_overlay":
                    // Position at right edge of Hearthstone window, just inside the border
                    // Start near top to accommodate full 30-card deck without scrolling
                    return new Point(
                        hsRect.Left + hsRect.Width - window.Width - 10,  // 10px margin from right edge
                        hsRect.Top + (hsRect.Height * 0.12)  // Start at 12% from top to fit full deck
                    );
                    
                case "interaction_overlay":
                    // Position under hero portrait based on user preference
                    // Positioned left of center, near bottom
                    return new Point(
                        hsRect.Left + (hsRect.Width * 0.295) - (window.Width * 0.5),  // ~29.5% from left (shifted right by 2%)
                        hsRect.Top + (hsRect.Height * 0.89)  // 89% down from top
                    );
                    
                case "hero_winrate_overlay":
                    // Position overlay to span full Hearthstone width for hero selection
                    // Heroes appear below the hero portraits
                    return new Point(
                        hsRect.Left,  // Align with left edge of Hearthstone
                        hsRect.Top + (hsRect.Height * 0.47)  // 47% from top (just below hero portraits)
                    );
                    
                default:
                    // Default positioning for unknown windows
                    return new Point(
                        hsRect.Left + (hsRect.Width * 0.5) - (window.Width * 0.5),
                        hsRect.Top + (hsRect.Height * 0.10)
                    );
            }
        }
        
        /// <summary>
        /// Get fallback position when Hearthstone is not available
        /// </summary>
        private Point GetFallbackPosition(RegisteredWindow registeredWindow)
        {
            // First try to use last valid position
            if (registeredWindow.LastValidPosition.HasValue)
            {
                return registeredWindow.LastValidPosition.Value;
            }
            
            // Otherwise center on target monitor or primary screen
            Screen targetScreen;
            if (registeredWindow.TargetMonitorIndex >= 0 && registeredWindow.TargetMonitorIndex < Screen.AllScreens.Length)
            {
                targetScreen = Screen.AllScreens[registeredWindow.TargetMonitorIndex];
            }
            else
            {
                targetScreen = Screen.PrimaryScreen;
            }
            
            var window = registeredWindow.Window;
            return new Point(
                targetScreen.WorkingArea.Left + (targetScreen.WorkingArea.Width - window.Width) / 2,
                targetScreen.WorkingArea.Top + (targetScreen.WorkingArea.Height - window.Height) / 2
            );
        }
        
        /// <summary>
        /// Check if position is valid on any connected screen
        /// </summary>
        private bool IsPositionValidOnAnyScreen(Point position, Window window)
        {
            var windowRect = new System.Drawing.Rectangle(
                (int)position.X, 
                (int)position.Y, 
                (int)window.Width, 
                (int)window.Height
            );
            
            return Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(windowRect));
        }
        
        /// <summary>
        /// Get nearest valid position if current position is off-screen
        /// </summary>
        private Point GetNearestValidPosition(Point position, Window window)
        {
            // Find the screen that contains most of the window or is nearest
            var windowRect = new System.Drawing.Rectangle(
                (int)position.X, 
                (int)position.Y, 
                (int)window.Width, 
                (int)window.Height
            );
            
            Screen bestScreen = Screen.PrimaryScreen;
            int maxOverlap = 0;
            
            foreach (var screen in Screen.AllScreens)
            {
                var intersection = System.Drawing.Rectangle.Intersect(screen.WorkingArea, windowRect);
                var overlap = intersection.Width * intersection.Height;
                if (overlap > maxOverlap)
                {
                    maxOverlap = overlap;
                    bestScreen = screen;
                }
            }
            
            // Constrain position to best screen's working area
            var x = Math.Max(bestScreen.WorkingArea.Left, 
                    Math.Min(position.X, bestScreen.WorkingArea.Right - window.Width));
            var y = Math.Max(bestScreen.WorkingArea.Top, 
                    Math.Min(position.Y, bestScreen.WorkingArea.Bottom - window.Height));
            
            return new Point(x, y);
        }
        
        /// <summary>
        /// Apply dimensions for highlight windows based on Hearthstone size
        /// </summary>
        private void ApplyHighlightDimensions(RegisteredWindow registeredWindow, Win32Helper.RECT hsRect)
        {
            var config = registeredWindow.Config;
            var window = registeredWindow.Window;
            
            if (config?.RelativeWidth != null && config.RelativeHeight != null && hsRect.Width > 0)
            {
                window.Width = hsRect.Width * config.RelativeWidth.Value;
                window.Height = hsRect.Height * config.RelativeHeight.Value;
            }
        }

        private System.Windows.Media.Color GetHighlightColor(double score)
        {
            // Standardized color scheme - consistent across all drafts
            // Colors represent relative card quality, not absolute scores
            if (score >= 90)
            {
                return System.Windows.Media.Colors.Gold;        // Excellent pick (top tier)
            }
            else if (score >= 70)
            {
                return System.Windows.Media.Colors.LimeGreen;   // Good pick (solid choice)
            }
            else if (score >= 50)
            {
                return System.Windows.Media.Colors.DeepSkyBlue; // Average pick (playable)
            }
            else
            {
                return System.Windows.Media.Colors.White;       // Below average (filler)
            }
        }

        private Window CreateHighlightWindow(int cardIndex, double score)
        {
            // This creates the same highlight window as CardHighlightService
            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = System.Windows.Media.Brushes.Transparent,
                ShowInTaskbar = false,
                Topmost = false,
                IsHitTestVisible = false
            };
            
            // Create glow effect
            var border = new System.Windows.Controls.Border
            {
                BorderThickness = new Thickness(8),
                CornerRadius = new System.Windows.CornerRadius(8),
                Background = System.Windows.Media.Brushes.Transparent
            };

            // Standardized color scheme based on consistent score ranges
            // This ensures same colors across all drafts for similar quality cards
            var glowColor = GetHighlightColor(score);

            // Animated glow effect
            var brush = new System.Windows.Media.LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new System.Windows.Media.GradientStop(glowColor, 0));
            brush.GradientStops.Add(new System.Windows.Media.GradientStop(
                System.Windows.Media.Color.FromArgb(128, glowColor.R, glowColor.G, glowColor.B), 0.5));
            brush.GradientStops.Add(new System.Windows.Media.GradientStop(glowColor, 1));
            
            border.BorderBrush = brush;

            // Add drop shadow for extra glow
            border.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = glowColor,
                BlurRadius = 20,
                ShadowDepth = 0,
                Opacity = 0.8
            };

            window.Content = border;
            return window;
        }

        /// <summary>
        /// SIMPLE: Returns true if exactly 3 hero options are active
        /// </summary>
        private bool HasThreeActiveHeroes()
        {
            try
            {
                // SIMPLIFIED: Just check if we have 3 hero options from MindVision
                // This is more reliable than complex Unity reflection after MindVision reset
                var heroes = _mindVisionService?.GetArenaHeroOptions();
                bool hasThree = heroes != null && heroes.Count == 3;
                
                // Only log when state changes to avoid spam
                if (hasThree != _lastHasThreeHeroes)
                {
                    _logger.LogInformation("Hero detection state changed: {HasThree} heroes detected", hasThree ? "3" : "0");
                    _lastHasThreeHeroes = hasThree;
                }
                
                return hasThree;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking Unity hero objects");
                return false;
            }
        }
        
        /// <summary>
        /// Check if we're in actual arena draft (not in lobby)
        /// </summary>
        private bool IsInActualArenaDraft()
        {
            try
            {
                var mindVision = _mindVisionService?.GetMindVisionInstance();
                if (mindVision == null) return false;
                
                // Access the HearthstoneImage via reflection
                var imageField = mindVision.GetType().GetField("image", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (imageField == null) return false;
                
                var hearthstoneImage = imageField.GetValue(mindVision);
                if (hearthstoneImage == null) return false;
                
                // Get DraftManager service
                var getServiceMethod = hearthstoneImage.GetType().GetMethod("GetService");
                if (getServiceMethod == null) return false;
                
                var draftManager = getServiceMethod.Invoke(hearthstoneImage, new object[] { "DraftManager" });
                if (draftManager == null) return false;
                
                // Check m_currentClientState
                dynamic draftManagerDynamic = draftManager;
                var clientState = (int)draftManagerDynamic["m_currentClientState"];
                
                // ArenaClientStateType values from ArenaClientStateType.cs enum
                const int Unknown = 0;
                const int Normal_Landing = 1;      // Arena lobby
                const int Normal_Draft = 2;         // Normal draft - card selection
                const int Normal_Redraft = 3;       // Normal redraft (picks 31-35)
                const int Normal_Ready = 4;         // Ready to play
                const int Normal_Playing = 5;       // In a game
                const int Normal_Results = 6;       // Viewing results
                const int Normal_Complete = 7;      // Run complete
                const int Underground_Landing = 8;  // Underground arena lobby
                const int Underground_Draft = 9;    // Underground draft - card selection
                const int Underground_Redraft = 10; // Underground redraft (picks 31-35)
                const int Underground_Ready = 11;   // Ready to play
                const int Underground_Playing = 12; // In a game
                const int Underground_Results = 13; // Viewing results
                const int Underground_Complete = 14;// Run complete
                
                // Track state transitions for grace period handling
                if (clientState != _lastArenaClientState)
                {
                    // State changed - log the transition
                    int previousState = _lastArenaClientState;
                    string oldStateName = GetArenaStateName(previousState);
                    string newStateName = GetArenaStateName(clientState);
                    
                    // Log to both regular log and debug file for easy visibility
                    string transitionMsg = $"[ARENA STATE] {oldStateName} ({previousState}) → {newStateName} ({clientState})";
                    _logger.LogWarning(transitionMsg); // Using Warning level so it stands out
                    
                    // Also log to debug file
                    var debugPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "overlay_debug.log");
                    File.AppendAllText(debugPath, $"[{DateTime.Now:HH:mm:ss.fff}] {transitionMsg}\n");
                    
                    // Check if we just entered draft from lobby (BEFORE updating state)
                    bool wasInLobby = (previousState == Normal_Landing || 
                                      previousState == Underground_Landing);
                    bool nowInDraft = (clientState == Normal_Draft || 
                                      clientState == Normal_Redraft ||
                                      clientState == Underground_Draft || 
                                      clientState == Underground_Redraft);
                    
                    if (wasInLobby && nowInDraft)
                    {
                        ProcessPendingShowRequests();
                    }
                    
                    _lastArenaClientState = clientState;
                    _lastArenaClientStateChange = DateTime.Now;
                }
                
                // We're in actual draft if state is Draft or Redraft (not Landing/Lobby)
                bool inActualDraft = (clientState == Normal_Draft || 
                                     clientState == Normal_Redraft ||
                                     clientState == Underground_Draft || 
                                     clientState == Underground_Redraft);
                
                // Log if we're in lobby to help debug
                if (clientState == Normal_Landing || clientState == Underground_Landing)
                {
                    _logger.LogDebug("In arena LOBBY (clientState={State}) - not actual draft", clientState);
                }
                
                return inActualDraft;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking if in actual arena draft");
                return false;
            }
        }

        /// <summary>
        /// Check if we're within the grace period after an arena state transition
        /// </summary>
        private bool IsInArenaStateTransition()
        {
            return (DateTime.Now - _lastArenaClientStateChange).TotalMilliseconds < ARENA_STATE_TRANSITION_GRACE_MS;
        }
        
        /// <summary>
        /// Process any pending overlay show requests when entering draft state
        /// </summary>
        private void ProcessPendingShowRequests()
        {
            // Process pending show requests (overlays that tried to show while in lobby)
            if (_pendingShowRequests.Count > 0)
            {
                _logger.LogInformation("Processing {Count} pending overlay show requests after entering draft", _pendingShowRequests.Count);
                
                var pendingList = _pendingShowRequests.ToList();
                _pendingShowRequests.Clear();
                
                foreach (var windowId in pendingList)
                {
                    _logger.LogInformation("Showing queued overlay: {WindowId}", windowId);
                    AnimateShowWindow(windowId);
                }
            }
            
            // Also restore any overlays that were hidden when we entered lobby
            if (_overlaysHiddenByLobby.Count > 0)
            {
                _logger.LogInformation("Restoring {Count} overlays that were hidden when entering lobby", _overlaysHiddenByLobby.Count);
                
                var hiddenList = _overlaysHiddenByLobby.ToList();
                _overlaysHiddenByLobby.Clear();
                
                foreach (var windowId in hiddenList)
                {
                    _logger.LogInformation("Restoring overlay hidden by lobby: {WindowId}", windowId);
                    AnimateShowWindow(windowId);
                }
            }
        }
        
        /// <summary>
        /// Determines if an overlay should only be shown during actual arena draft (not in lobby)
        /// </summary>
        private bool IsDraftOnlyOverlay(string windowId)
        {
            // These overlays should ONLY appear during actual card selection, not in lobby
            var draftOnlyOverlays = new HashSet<string>
            {
                "score_overlay",          // Card scores
                "chat_overlay",            // AI recommendations
                "interaction_overlay",     // Re-analyze buttons
                "coverage_overlay",        // Deck coverage analysis (correct name)
                "deck_tracker_overlay"     // Deck tracker
            };
            
            // Hero winrate overlay is NOT draft-only - it shows during hero selection
            // which is a different state
            
            return draftOnlyOverlays.Contains(windowId);
        }
        
        /// <summary>
        /// Get friendly name for arena client state
        /// </summary>
        private string GetArenaStateName(int state)
        {
            switch (state)
            {
                case 0: return "Unknown";
                case 1: return "Normal_Landing";
                case 2: return "Normal_Draft";
                case 3: return "Normal_Redraft";
                case 4: return "Normal_Ready";
                case 5: return "Normal_Playing";
                case 6: return "Normal_Results";
                case 7: return "Normal_Complete";
                case 8: return "Underground_Landing";
                case 9: return "Underground_Draft";
                case 10: return "Underground_Redraft";
                case 11: return "Underground_Ready";
                case 12: return "Underground_Playing";
                case 13: return "Underground_Results";
                case 14: return "Underground_Complete";
                case -1: return "Initial/None";
                default: return $"State_{state}";
            }
        }
        
        /// <summary>
        /// SIMPLE: Show hero winrate overlay if and only if 3 heroes are active
        /// </summary>
        private void UpdateHeroWinrateOverlay()
        {
            // SIMPLE RULE: 3 active heroes = show, otherwise hide
            bool hasThreeHeroes = HasThreeActiveHeroes();
            bool overlayExists = _windows.ContainsKey("hero_winrate_overlay");
            
            // Log periodically to track if this is being called
            if (DateTime.Now.Second % 5 == 0) // Log every 5 seconds
            {
                _logger.LogDebug("UpdateHeroWinrateOverlay - HasThreeHeroes: {HasHeroes}, OverlayExists: {Exists}", hasThreeHeroes, overlayExists);
            }
            
            if (!overlayExists) return;
            
            var overlay = _windows["hero_winrate_overlay"];
            
            if (hasThreeHeroes && !overlay.IsVisible)
            {
                _logger.LogInformation("SIMPLE: 3 heroes detected - showing hero winrate overlay");
                AnimateShowWindow("hero_winrate_overlay");
            }
            else if (!hasThreeHeroes && overlay.IsVisible)
            {
                _logger.LogInformation("SIMPLE: Not 3 heroes - hiding hero winrate overlay");
                AnimateHideWindow("hero_winrate_overlay");
            }
        }
        
        /// <summary>
        /// Hide all card draft overlays if we're in arena lobby
        /// </summary>
        private void UpdateCardDraftOverlays()
        {
            // Skip check during state transitions to prevent race conditions
            if (IsInArenaStateTransition())
            {
                _logger.LogDebug("Skipping draft overlay update - in arena state transition grace period");
                return;
            }
            
            // Check if we're in actual draft or just in lobby
            bool inActualDraft = IsInActualArenaDraft();
            
            // List of card draft overlays that shouldn't show in lobby
            var cardDraftOverlays = new[] 
            { 
                "score_overlay", 
                "chat_overlay", 
                "interaction_overlay",
                "coverage_overlay",
                "deck_tracker_overlay"
            };
            
            foreach (var overlayId in cardDraftOverlays)
            {
                if (!_windows.ContainsKey(overlayId)) continue;
                
                var overlay = _windows[overlayId];
                
                // If we're in lobby and overlay is visible, hide it and track it
                if (!inActualDraft && overlay.IsVisible)
                {
                    _logger.LogInformation("In arena lobby - hiding {OverlayId}", overlayId);
                    _overlaysHiddenByLobby.Add(overlayId); // Track that we hid this
                    AnimateHideWindow(overlayId);
                }
                // Note: We don't auto-show here - let the normal events handle showing
            }
        }

        private void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, 
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (hwnd == _hearthstoneHandle || hwnd == Win32Helper.GetForegroundWindow())
            {
                Application.Current.Dispatcher.BeginInvoke(() => UpdateAllWindows());
            }
        }
        
        private void MinimizeEventProc(IntPtr hWinEventHook, uint eventType,
            IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            // Only care about Hearthstone window
            if (hwnd != _hearthstoneHandle) return;
            
            Application.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (eventType == Win32Helper.EVENT_SYSTEM_MINIMIZESTART)
                {
                    _logger.LogInformation("[EVENT] Hearthstone minimize detected via event hook");
                    HandleHearthstoneMinimized("Event");
                    _lastHearthstoneMinimized = true;
                }
                else if (eventType == Win32Helper.EVENT_SYSTEM_MINIMIZEEND)
                {
                    _logger.LogInformation("[EVENT] Hearthstone restore detected via event hook");
                    HandleHearthstoneRestored("Event");
                    _lastHearthstoneMinimized = false;
                }
            }));
        }
        
        private void HandleHearthstoneMinimized(string source)
        {
            _logger.LogInformation("Hearthstone minimized (source: {Source}) - hiding all overlays", source);
            
            var visibleWindows = _windows.Values.Where(w => w.IsVisible).ToList();
            
            // Save the IDs of windows that were visible before minimize
            _windowsVisibleBeforeMinimize.Clear();
            _windowsVisibleBeforeMinimize.AddRange(visibleWindows.Select(w => w.Id));
            _logger.LogInformation("Saving visible windows before minimize: {Windows}", string.Join(", ", _windowsVisibleBeforeMinimize));
            
            foreach (var window in visibleWindows)
            {
                // Use Hide() instead of Visibility.Collapsed to maintain IsVisible state
                Application.Current.Dispatcher.Invoke(() =>
                {
                    window.Window.Hide();
                });
            }
        }
        
        private void HandleHearthstoneRestored(string source)
        {
            _logger.LogInformation("Hearthstone restored (source: {Source}) - restoring previously visible windows: {Windows}", 
                source, string.Join(", ", _windowsVisibleBeforeMinimize));
            
            // Restore only the windows that were visible before minimize
            foreach (var windowId in _windowsVisibleBeforeMinimize)
            {
                if (_windows.TryGetValue(windowId, out var window))
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        // Reposition before showing in case Hearthstone moved
                        UpdateWindowPosition(window);
                        window.Window.Show();
                        window.IsVisible = true;
                        _logger.LogDebug("Restored window: {WindowId}", windowId);
                    });
                }
                else
                {
                    _logger.LogWarning("Could not restore window {WindowId} - no longer registered", windowId);
                }
            }
            
            // Clear the saved state after restore
            _windowsVisibleBeforeMinimize.Clear();
        }

        private void OnUpdateTimerTick(object sender, EventArgs e)
        {
            UpdateAllWindows();
        }

        private void UpdateAllWindows()
        {
            var previousHandle = _hearthstoneHandle;
            _hearthstoneHandle = Win32Helper.FindHearthstoneWindow();
            
            if (_hearthstoneHandle == IntPtr.Zero)
            {
                // Hearthstone not found - hide all windows
                HideAllWindows();
                return;
            }
            
            // SIMPLE: Update hero winrate overlay based on active hero count
            UpdateHeroWinrateOverlay();
            
            // Check and hide card draft overlays if we're in arena lobby
            UpdateCardDraftOverlays();
            
            // Check if Hearthstone just reappeared or moved to different instance
            if (previousHandle == IntPtr.Zero && _hearthstoneHandle != IntPtr.Zero)
            {
                _logger.LogInformation("Hearthstone reappeared - repositioning all visible windows");
                
                // Reposition all visible windows since Hearthstone is back
                foreach (var window in _windows.Values.Where(w => w.IsVisible))
                {
                    UpdateWindowPosition(window, force: true);
                }
            }
            
            bool isForeground = Win32Helper.IsHearthstoneForeground();
            bool isMinimized = Win32Helper.IsHearthstoneMinimized();
            
            // Log state changes
            if (_lastHearthstoneForeground != isForeground || _lastHearthstoneMinimized != isMinimized)
            {
                _logger.LogInformation("Hearthstone state changed: Foreground={IsForeground}, Minimized={IsMinimized}", 
                    isForeground, isMinimized);
                _lastHearthstoneForeground = isForeground;
            }
            
            // Handle Hearthstone minimize/restore - check BEFORE updating _lastHearthstoneMinimized
            // This is now primarily handled by event hooks, but kept as fallback
            if (_lastHearthstoneMinimized != isMinimized)
            {
                if (isMinimized)
                {
                    HandleHearthstoneMinimized("Timer");
                }
                else
                {
                    HandleHearthstoneRestored("Timer");
                }
                
                _lastHearthstoneMinimized = isMinimized;
            }
            
            // Always update positions for visible highlight windows (for smooth tracking)
            foreach (var window in _windows.Values.Where(w => w.Type == WindowType.Highlight && w.IsVisible))
            {
                UpdateWindowPosition(window);
            }
            
            // Update positions for MainOverlay windows (ChatOverlay and ScoreOverlay)
            foreach (var window in _windows.Values.Where(w => w.Type == WindowType.MainOverlay && w.IsVisible))
            {
                UpdateWindowPosition(window);
            }
            
            // Always update z-order through ZOrderService (it handles state change detection internally)
            _zOrderService.UpdateAllWindowZOrder(isForeground, isMinimized);
        }

        #endregion

        
        public void Dispose()
        {
            _updateTimer?.Stop();
            
            // Cleanup event hooks
            if (_hook != IntPtr.Zero)
            {
                Win32Helper.UnhookWinEvent(_hook);
                _hook = IntPtr.Zero;
            }
            
            if (_minimizeEventHook != IntPtr.Zero)
            {
                Win32Helper.UnhookWinEvent(_minimizeEventHook);
                _minimizeEventHook = IntPtr.Zero;
                _logger.LogInformation("Minimize event hook cleaned up");
            }
            
            // Unsubscribe from events
            if (_mindVisionService != null)
            {
                _mindVisionService.SceneChanged -= OnSceneChanged;
                _mindVisionService.DraftStateChanged -= OnDraftStateChanged;
            }
            
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            
            SaveWindowPositions();
            
            foreach (var window in _windows.Values)
            {
                window.Window?.Close();
            }
            
            _windows.Clear();
        }
    }
}