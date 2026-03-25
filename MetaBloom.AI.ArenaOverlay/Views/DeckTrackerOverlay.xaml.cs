using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.ViewModels;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views
{
    /// <summary>
    /// Interaction logic for DeckTrackerOverlay.xaml
    /// </summary>
    public partial class DeckTrackerOverlay : Window
    {
        private readonly IWindowManager _windowManager;
        private readonly ILogger<DeckTrackerOverlay> _logger;
        private readonly DeckTrackerViewModel _viewModel;

        public DeckTrackerOverlay(
            IWindowManager windowManager,
            ILogger<DeckTrackerOverlay> logger,
            DeckTrackerViewModel viewModel)
        {
            _logger = logger;
            _logger.LogInformation("DeckTrackerOverlay constructor called");
            
            InitializeComponent();
            _windowManager = windowManager;
            _viewModel = viewModel;
            
            DataContext = _viewModel;
            _logger.LogInformation($"DataContext set to DeckTrackerViewModel with {_viewModel.DeckCards?.Count ?? 0} cards");
            
            InitializeWindow();
        }

        private void InitializeWindow()
        {
            _logger.LogDebug("Initializing DeckTrackerOverlay window properties");
            
            // Configure window for overlay
            this.WindowStyle = WindowStyle.None;
            this.AllowsTransparency = true;
            this.ShowInTaskbar = false;
            this.Topmost = false; // WindowManager handles this
            this.ResizeMode = ResizeMode.NoResize;
            
            // Start hidden at 0,0 - WindowManager will position before showing
            this.Left = 0;
            this.Top = 0;
            this.Visibility = Visibility.Hidden;
            
            _logger.LogInformation($"DeckTrackerOverlay initialized: Size={Width}x{Height}, Position=({Left},{Top}), Visibility={Visibility}");
            
            // Hook up loaded event
            this.Loaded += OnWindowLoaded;
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            _logger.LogInformation("DeckTrackerOverlay window loaded event fired");
            
            // Apply Win32 flags to prevent focus stealing
            Win32Helper.SetupOverlayWindow(this, clickThrough: false);
            
            // Apply DPI scaling
            ApplyDpiScaling();
            
            // Trigger hydration to restore state if available
            _viewModel?.Hydrate();
            
            _logger.LogInformation($"DeckTrackerOverlay fully loaded and configured with hydration - DataContext cards: {(_viewModel?.DeckCards?.Count ?? 0)}");
            
            // Log binding status
            var itemsControl = this.FindName("CardListControl") as System.Windows.Controls.ItemsControl;
            if (itemsControl != null)
            {
                _logger.LogDebug($"ItemsControl found, ItemsSource has {itemsControl.Items.Count} items");
            }
            else
            {
                _logger.LogWarning("ItemsControl 'CardListControl' not found in XAML");
            }
        }
        
        private void ApplyDpiScaling()
        {
            try
            {
                // Get the DPI of the current monitor
                var source = PresentationSource.FromVisual(this);
                if (source != null)
                {
                    var dpiX = source.CompositionTarget.TransformToDevice.M11;
                    var dpiY = source.CompositionTarget.TransformToDevice.M22;
                    
                    _logger.LogInformation($"DPI Scaling detected: X={dpiX:F2}, Y={dpiY:F2}");
                    
                    // Apply inverse scaling to make the overlay appear the same size on all DPI settings
                    // This ensures 100% scaling = 1.0, 125% = 0.8, 150% = 0.667, etc.
                    if (Math.Abs(dpiX - 1.0) > 0.01 || Math.Abs(dpiY - 1.0) > 0.01)
                    {
                        var scaleTransform = new ScaleTransform(1.0 / dpiX, 1.0 / dpiY);
                        this.LayoutTransform = scaleTransform;
                        
                        // Adjust window size to compensate for the scaling
                        this.Width = this.Width * dpiX;
                        this.Height = this.Height * dpiY;
                        
                        _logger.LogInformation($"Applied DPI compensation: Window scaled to {Width}x{Height}, Layout scale: {1.0/dpiX:F2}");
                    }
                }
                else
                {
                    _logger.LogWarning("Could not get PresentationSource for DPI scaling");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to apply DPI scaling");
            }
        }
    }
}