using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.ViewModels.Dashboard;
using MetaBloom.AI.ArenaOverlay.Views.Dashboard.Arena;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views.Dashboard
{
    /// <summary>
    /// Main dashboard window with 1→2→3 navigation pattern
    /// </summary>
    public partial class MainDashboard : Window
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<MainDashboard> _logger;
        private readonly IEventBus _eventBus;
        private readonly IMindVisionService _mindVisionService;
        private readonly IHearthstoneMonitor _hearthstoneMonitor;
        private readonly IWindowManager _windowManager;
        private readonly DashboardViewModel _viewModel;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        
        private string _currentFeature = "Arena";
        private OverlayControlsPopup _overlayControlsPopup;
        private bool _isMindVisionReady = false;

        public MainDashboard(
            IServiceProvider serviceProvider,
            ILogger<MainDashboard> logger,
            IEventBus eventBus,
            IMindVisionService mindVisionService,
            IHearthstoneMonitor hearthstoneMonitor,
            IWindowManager windowManager)
        {
            InitializeComponent();
            
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _mindVisionService = mindVisionService ?? throw new ArgumentNullException(nameof(mindVisionService));
            _hearthstoneMonitor = hearthstoneMonitor ?? throw new ArgumentNullException(nameof(hearthstoneMonitor));
            _windowManager = windowManager ?? throw new ArgumentNullException(nameof(windowManager));
            
            _viewModel = _serviceProvider.GetRequiredService<DashboardViewModel>();
            DataContext = _viewModel;
            
            // Defer heavy initialization to avoid blocking UI
            _logger.LogInformation("MainDashboard constructor completed, deferring initialization");
            
            // Use Loaded event to complete initialization after window is shown
            this.Loaded += OnMainDashboardLoaded;
        }

        private async void OnMainDashboardLoaded(object sender, RoutedEventArgs e)
        {
            // Unsubscribe to prevent multiple calls
            this.Loaded -= OnMainDashboardLoaded;
            
            _logger.LogInformation("MainDashboard loaded, starting deferred initialization");
            
            // Show initial UI immediately
            // NavigateToFeature("Arena"); - Now handled by ViewModel initialization
            _viewModel.NavigateToArenaCommand.Execute(null);
            UpdateConnectionStatus();
            
            // Subscribe to events on background thread to avoid blocking
            await Task.Run(() =>
            {
                try
                {
                    _logger.LogDebug("Subscribing to events in background...");
                    var stopwatch = Stopwatch.StartNew();
                    
                    SubscribeToEvents();
                    
                    _logger.LogInformation("Event subscriptions completed in {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error subscribing to events");
                }
            });
            
            _logger.LogInformation("MainDashboard initialization complete");
        }
        
        public void NavigateToChat()
        {
            _logger.LogInformation("NavigateToChat called from external source");
            if (_viewModel.CurrentViewModel is ArenaNavigationViewModel arenaNav)
            {
                arenaNav.NavigateToChat();
            }
            else
            {
                // Navigate to Arena and then to Chat
                _viewModel.NavigateToArenaCommand.Execute(null);
                if (_viewModel.CurrentViewModel is ArenaNavigationViewModel nav)
                {
                    nav.NavigateToChat();
                }
            }
        }
        
        private void SubscribeToEvents()
        {
            // Hearthstone connection events
            _hearthstoneMonitor.StatusChanged += OnHearthstoneStatusChanged;
            
            // Game state events - moved to OnMindVisionReady
            // _mindVisionService.SceneChanged += OnSceneChanged;
            // _mindVisionService.DraftStateChanged += OnDraftStateChanged;
            
            // MindVision ready event - MUST subscribe to this to know when safe to use MindVision
            _subscriptions.Add(_eventBus.Subscribe<MindVisionReadyEvent>(OnMindVisionReady));
            
            // Arena events
            _subscriptions.Add(_eventBus.Subscribe<HearthstoneDetectedEvent>(OnHearthstoneDetected));
            _subscriptions.Add(_eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected));
            _subscriptions.Add(_eventBus.Subscribe<UserPickedCardEvent>(OnUserPickedCard));
            _subscriptions.Add(_eventBus.Subscribe<AiResponseChunkEvent>(OnAiResponseChunk));
            _subscriptions.Add(_eventBus.Subscribe<DraftExitedEvent>(OnDraftExited));
        }

        private void UpdateConnectionStatus()
        {
            Dispatcher.Invoke(() =>
            {
                if (_hearthstoneMonitor.IsHearthstoneRunning)
                {
                    ConnectionStatus.Text = "🟢 Connected to Hearthstone";
                    ConnectionStatus.Foreground = TryFindResource("ConnectionActiveColor") as System.Windows.Media.Brush ?? 
                        new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(144, 238, 144));
                }
                else
                {
                    ConnectionStatus.Text = "⚫ Waiting for Hearthstone";
                    ConnectionStatus.Foreground = TryFindResource("ConnectionInactiveColor") as System.Windows.Media.Brush ?? 
                        new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 128, 128));
                }
            });
        }
        
        public void ShowLoadingOverlay(string message = "Loading...")
        {
            Dispatcher.Invoke(() =>
            {
                LoadingText.Text = message;
                LoadingOverlay.Visibility = Visibility.Visible;
                
                // Fade in animation
                var fadeIn = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(200)
                };
                LoadingOverlay.BeginAnimation(OpacityProperty, fadeIn);
            });
        }
        
        public void HideLoadingOverlay()
        {
            Dispatcher.Invoke(() =>
            {
                // Fade out animation
                var fadeOut = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(200)
                };
                fadeOut.Completed += (s, e) => LoadingOverlay.Visibility = Visibility.Collapsed;
                LoadingOverlay.BeginAnimation(OpacityProperty, fadeOut);
            });
        }

        #region Event Handlers

        private void OnSettingsClicked(object sender, RoutedEventArgs e)
        {
            if (_overlayControlsPopup == null)
            {
                _overlayControlsPopup = new OverlayControlsPopup(_windowManager, _logger);
            }
            
            // Position popup near settings button
            var button = sender as Button;
            var buttonPosition = button.PointToScreen(new Point(0, 0));
            
            _overlayControlsPopup.Left = buttonPosition.X - _overlayControlsPopup.Width + button.ActualWidth;
            _overlayControlsPopup.Top = buttonPosition.Y + button.ActualHeight;
            
            _overlayControlsPopup.Show();
        }

        private void OnHearthstoneStatusChanged(object sender, HearthstoneStatusChangedEventArgs e)
        {
            UpdateConnectionStatus();
            _viewModel.IsHearthstoneRunning = e.IsRunning;
        }

        private void OnSceneChanged(object sender, SceneChangedEventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _viewModel.CurrentScene = e.NewScene?.ToString() ?? "Unknown";
                StatusText.Text = $"Scene: {_viewModel.CurrentScene}";
            });
        }

        private void OnDraftStateChanged(object sender, DraftStateChangedEventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _viewModel.IsInDraft = e.IsInDraft;
                _viewModel.CurrentPickNumber = e.PickNumber;
                
                if (e.IsInDraft && e.PickNumber.HasValue)
                {
                    StatusText.Text = $"Draft: Pick {e.PickNumber}/30";
                }
            });
        }
        

        private void OnHearthstoneDetected(HearthstoneDetectedEvent evt)
        {
            UpdateConnectionStatus();
        }

        private void OnMindVisionReady(MindVisionReadyEvent evt)
        {
            _isMindVisionReady = evt.IsReady;
            _logger.LogInformation("Dashboard received MindVisionReadyEvent: IsReady={IsReady}", evt.IsReady);
            
            if (_isMindVisionReady)
            {
                // NOW it's safe to subscribe to MindVision events
                _mindVisionService.SceneChanged += OnSceneChanged;
                _mindVisionService.DraftStateChanged += OnDraftStateChanged;
                
                // Update UI with current state
                Dispatcher.Invoke(() =>
                {
                    // Get current scene and draft state
                    var currentScene = _mindVisionService.GetCurrentScene();
                    if (currentScene != null)
                    {
                        _viewModel.CurrentScene = currentScene.ToString();
                        StatusText.Text = $"Scene: {_viewModel.CurrentScene}";
                    }
                });
                
                _logger.LogInformation("Dashboard subscribed to MindVision events and updated UI state");
            }
        }

        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            Dispatcher.Invoke(() =>
            {
                _viewModel.LastCardsDetected = evt.CardOptions;
                _viewModel.CurrentPickNumber = evt.PickNumber;
            });
        }

        private void OnUserPickedCard(UserPickedCardEvent evt)
        {
            Dispatcher.Invoke(() =>
            {
                _viewModel.LastPickedCard = evt.CardName;
            });
        }

        private void OnAiResponseChunk(AiResponseChunkEvent evt)
        {
            if (evt.IsComplete)
            {
                Dispatcher.Invoke(() =>
                {
                    _viewModel.LastAiRecommendation = evt.Chunk;
                });
            }
        }

        private void OnDraftExited(DraftExitedEvent evt)
        {
            Dispatcher.Invoke(() =>
            {
                _viewModel.IsInDraft = false;
                _viewModel.CurrentPickNumber = null;
                StatusText.Text = "Draft completed";
            });
        }

        #endregion

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            
            // Cleanup subscriptions
            _hearthstoneMonitor.StatusChanged -= OnHearthstoneStatusChanged;
            
            // Only unsubscribe from MindVision events if we subscribed to them
            if (_isMindVisionReady)
            {
                _mindVisionService.SceneChanged -= OnSceneChanged;
                _mindVisionService.DraftStateChanged -= OnDraftStateChanged;
            }
            
            foreach (var subscription in _subscriptions)
            {
                subscription?.Dispose();
            }
            
            _overlayControlsPopup?.Close();
            
            _logger.LogInformation("MainDashboard closed");
        }
    }
}