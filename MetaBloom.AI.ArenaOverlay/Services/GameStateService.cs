using System;
using System.Threading;
using System.Windows.Threading;
using HackF5.UnitySpy.HearthstoneLib;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service that detects and tracks the current Hearthstone game state
    /// </summary>
    public class GameStateService : IGameStateService, IDisposable
    {
        private readonly ILogger<GameStateService> _logger;
        private readonly IEventBus _eventBus;
        private readonly IWindowManager _windowManager;
        private readonly IDeckTrackingService _deckTrackingService;
        private readonly IMindVisionService _mindVisionService;
        private DispatcherTimer _stateCheckTimer;
        private GameState _currentState;
        private IDisposable _cardsDetectedSubscription;
        private IDisposable _userPickedSubscription;
        
        public GameState CurrentState => _currentState;

        public GameStateService(
            ILogger<GameStateService> logger,
            IEventBus eventBus,
            IWindowManager windowManager,
            IDeckTrackingService deckTrackingService,
            IMindVisionService mindVisionService)
        {
            _logger = logger;
            _eventBus = eventBus;
            _windowManager = windowManager;
            _deckTrackingService = deckTrackingService;
            _mindVisionService = mindVisionService;
            _currentState = GameState.Unknown;
            
            _logger.LogInformation("GameStateService initialized with shared MindVisionService");
            
            // Subscribe to events that indicate state changes
            _cardsDetectedSubscription = _eventBus.Subscribe<CardsDetectedEvent>(evt =>
            {
                // Cards detected means we're in draft mode
                _logger.LogInformation("GameStateService - CardsDetectedEvent received, changing state to DraftInProgress");
                UpdateState(GameState.DraftInProgress);
            });
            
            _userPickedSubscription = _eventBus.Subscribe<UserPickedCardEvent>(evt =>
            {
                // Still in draft after picking
                UpdateState(GameState.DraftInProgress);
            });
            
            // Subscribe to deck tracking events for game state
            _deckTrackingService.MatchStarted += OnMatchStarted;
            _deckTrackingService.MatchEnded += OnMatchEnded;
        }

        public void StartMonitoring()
        {
            if (_stateCheckTimer != null) return;
            
            _stateCheckTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(2) // Check every 2 seconds
            };
            _stateCheckTimer.Tick += OnStateCheckTick;
            _stateCheckTimer.Start();
            
            // Do initial check
            CheckGameState();
            
            _logger.LogInformation("Started monitoring game state");
        }

        public void StopMonitoring()
        {
            _stateCheckTimer?.Stop();
            _stateCheckTimer = null;
            _logger.LogInformation("Stopped monitoring game state");
        }

        private void OnStateCheckTick(object sender, EventArgs e)
        {
            CheckGameState();
        }

        private void CheckGameState()
        {
            try
            {
                // Since MindVision doesn't expose GetImage(), we'll rely on events
                // The CardsDetectedEvent and UserPickedCardEvent already update to DraftInProgress
                // For now, we'll keep the state as-is and rely on event-driven updates
                
                // In the future, we could:
                // 1. Monitor Hearthstone log files
                // 2. Use memory reading to detect game state
                // 3. Extend MindVision API if possible
                
                // For now, just check if Hearthstone is running
                var hearthstoneHandle = Win32Helper.FindHearthstoneWindow();
                if (hearthstoneHandle == IntPtr.Zero)
                {
                    UpdateState(GameState.Unknown);
                    return;
                }
                
                // If we don't have specific state info and HS is running, assume menu
                if (_currentState == GameState.Unknown)
                {
                    UpdateState(GameState.Menu);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking game state");
                UpdateState(GameState.Unknown);
            }
        }

        private void UpdateState(GameState newState)
        {
            if (_currentState != newState)
            {
                var oldState = _currentState;
                _currentState = newState;
                
                _logger.LogInformation("GameStateService.UpdateState - State changed from {OldState} to {NewState}", oldState, newState);
                
                // Update window manager
                _windowManager.SetGameState(newState);
            }
        }

        private void OnMatchStarted(object sender, MatchEventArgs e)
        {
            _logger.LogInformation("GameStateService.OnMatchStarted - Match started detected, changing state to GameInProgress");
            UpdateState(GameState.GameInProgress);
        }
        
        private void OnMatchEnded(object sender, EventArgs e)
        {
            _logger.LogInformation("GameStateService.OnMatchEnded - Match ended detected, changing state to Menu");
            // Go back to menu state when match ends
            UpdateState(GameState.Menu);
        }
        
        public void Dispose()
        {
            StopMonitoring();
            _cardsDetectedSubscription?.Dispose();
            _userPickedSubscription?.Dispose();
            
            if (_deckTrackingService != null)
            {
                _deckTrackingService.MatchStarted -= OnMatchStarted;
                _deckTrackingService.MatchEnded -= OnMatchEnded;
            }
        }
    }
}