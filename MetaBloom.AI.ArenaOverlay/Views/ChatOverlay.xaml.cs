using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.ViewModels;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views
{
    public partial class ChatOverlay : Window
    {
        private readonly ChatViewModel _viewModel;
        private readonly ICardDetectionService _cardDetectionService;
        private readonly IWindowManager _windowManager;
        private readonly ITextFormatterService _textFormatterService;
        private readonly IAssetService _assetService;
        private readonly IEventBus _eventBus;
        private readonly ILogger<ChatOverlay> _logger;

        public ChatOverlay(
            ChatViewModel viewModel,
            ICardDetectionService cardDetectionService,
            IWindowManager windowManager,
            ITextFormatterService textFormatterService,
            IAssetService assetService,
            IEventBus eventBus,
            ILogger<ChatOverlay> logger)
        {
            InitializeComponent();
            
            _viewModel = viewModel;
            _cardDetectionService = cardDetectionService;
            _windowManager = windowManager;
            _textFormatterService = textFormatterService;
            _assetService = assetService;
            _eventBus = eventBus;
            _logger = logger;
            
            DataContext = _viewModel;
            
            // Inject the formatter service into the FormattedTextView control
            AiResponseView.SetFormatterService(_textFormatterService);
            
            // Note: Visibility is now controlled by WindowManager, not ViewModel events
            
            // Initialize window properties
            InitializeWindow();
            
            // Start services
            StartServices();
        }

        private void InitializeWindow()
        {
            try
            {
                // Configure window for overlay
                this.WindowStyle = WindowStyle.None;
                this.AllowsTransparency = true;
                this.ShowInTaskbar = false;
                this.Topmost = false; // WindowManager will handle topmost state
                this.ResizeMode = ResizeMode.NoResize;
                
                // Start hidden - WindowManager will show when needed
                this.Visibility = Visibility.Hidden;
                
                // WindowManager will handle positioning
                this.Left = 0;
                this.Top = 0;
                
                _logger.LogInformation("ChatOverlay window initialized (hidden)");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing ChatOverlay window");
            }
        }

        private void StartServices()
        {
            try
            {
                // Start card detection - with null check we added earlier, this is safe
                // It will log a warning and return if MindVision isn't ready yet
                _cardDetectionService.StartDetection();
                
                _logger.LogInformation("ChatOverlay services start attempted");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting ChatOverlay services");
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // Setup window like HDT does - with WS_EX_NOACTIVATE so it never steals focus
                // This prevents the Z-order fighting when clicking on Hearthstone
                Win32Helper.SetupOverlayWindow(this, clickThrough: false);
                
                // Note: We keep clickThrough as false so buttons work
                // But WS_EX_NOACTIVATE means clicking won't steal focus from Hearthstone
                
                // Load assets with DPI awareness
                LoadParchmentBackground();
                LoadContainerAsset();
                
                _logger.LogInformation("ChatOverlay configured with WS_EX_NOACTIVATE style and assets loaded");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error setting up overlay window styles");
            }
        }





        
        // Removed OnOverlayVisibilityChanged - WindowManager now controls visibility

        // AnimateShow removed - WindowManager.AnimateShowWindow() handles this now

        // AnimateHide removed - WindowManager.AnimateHideWindow() handles this now
        
        // FadeOutGently removed - WindowManager.AnimateHideWindow() handles this now

        private void OnOpenChatClicked(object sender, RoutedEventArgs e)
        {
            try
            {
                _logger.LogInformation("Opening full chat in dashboard with context: Hero={Hero}, Pick={Pick}, Phase={Phase}, DeckSize={Size}",
                    _viewModel.HeroClass, _viewModel.PickNumber, _viewModel.DraftPhase, _viewModel.CurrentDeck?.Count ?? 0);
                
                // Publish event to open dashboard with chat context
                _eventBus.Publish(new OpenDashboardChatEvent
                {
                    CurrentDeck = _viewModel.CurrentDeck,
                    HeroClass = _viewModel.HeroClass,
                    PickNumber = _viewModel.PickNumber,
                    LastRecommendation = _viewModel.AiExplanation,
                    DraftPhase = _viewModel.DraftPhase
                });
                
                // Open or focus the dashboard
                Application.Current.Dispatcher.Invoke(() =>
                {
                    var dashboard = Application.Current.Windows
                        .OfType<Dashboard.MainDashboard>()
                        .FirstOrDefault();
                    
                    if (dashboard == null)
                    {
                        // Dashboard should already exist from app startup
                        // If not, just log and return
                        _logger.LogWarning("Dashboard not found - user must open from system tray");
                        return;
                    }
                    
                    // Dashboard exists, bring to front
                    if (dashboard.WindowState == WindowState.Minimized)
                        dashboard.WindowState = WindowState.Normal;
                    dashboard.Activate();
                    dashboard.Show();
                    
                    // Navigate to chat view (will be handled by dashboard)
                    dashboard.NavigateToChat();
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error opening dashboard chat");
            }
        }
        
        protected override void OnClosed(EventArgs e)
        {
            try
            {
                // Stop services
                _cardDetectionService?.StopDetection();
                
                // Position saving removed - overlay uses fixed positioning
                
                _logger.LogInformation("ChatOverlay closed");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during ChatOverlay cleanup");
            }
            
            base.OnClosed(e);
        }
        
        private void LoadParchmentBackground()
        {
            try
            {
                // Load parchment background from file system
                var parchmentPath = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Assets", "Images", "ChatOverlay", "chatoverlay-background.png");
                
                if (System.IO.File.Exists(parchmentPath))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(parchmentPath, UriKind.Absolute);
                    bitmap.EndInit();
                    
                    var imageBrush = new ImageBrush(bitmap)
                    {
                        Stretch = Stretch.UniformToFill,
                        Opacity = 0.95,
                        Viewport = new Rect(0.00, 0.02, 0.99, 0.96),
                        ViewportUnits = BrushMappingMode.RelativeToBoundingBox
                    };
                    
                    ParchmentContainer.Background = imageBrush;
                    _logger.LogInformation("Loaded parchment background from: {Path}", parchmentPath);
                }
                else
                {
                    _logger.LogWarning("Parchment background not found at: {Path}", parchmentPath);
                    // Fallback to solid color
                    ParchmentContainer.Background = new SolidColorBrush(Color.FromArgb(230, 18, 18, 18));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading parchment background");
                // Fallback to solid color
                ParchmentContainer.Background = new SolidColorBrush(Color.FromArgb(230, 18, 18, 18));
            }
        }
        
        private void LoadContainerAsset()
        {
            try
            {
                // AssetService will automatically look for DPI variants
                // Load from the ChatOverlay subfolder (AssetService prepends "Assets/")
                var containerPath = "Images/ChatOverlay/container_chat.png";
                
                // The AssetService expects Windows naming convention
                // Your files use @ notation, so we need to handle that
                var containerImage = _assetService.LoadImageForDpi(containerPath);
                
                if (containerImage != null)
                {
                    // Update the container image source
                    ContainerImage.Source = containerImage;
                    _logger.LogInformation("Loaded ChatOverlay container asset with DPI support");
                }
                else
                {
                    // Fall back to the default image specified in XAML
                    _logger.LogDebug("Using default container image from XAML");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading container asset");
            }
        }
    }
}
