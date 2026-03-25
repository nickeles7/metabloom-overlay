using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.ViewModels;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views
{
    /// <summary>
    /// Interaction logic for CoverageOverlay.xaml
    /// </summary>
    public partial class CoverageOverlay : Window
    {
        private readonly IWindowManager _windowManager;
        private readonly ILogger<CoverageOverlay> _logger;
        private readonly CoverageViewModel _viewModel;
        private readonly IEventBus _eventBus;
        private readonly IAssetService _assetService;

        public CoverageOverlay(
            IWindowManager windowManager,
            IEventBus eventBus,
            IAssetService assetService,
            ILogger<CoverageOverlay> logger,
            CoverageViewModel viewModel)
        {
            _logger = logger;
            _logger.LogInformation("CoverageOverlay constructor called");
            
            InitializeComponent();
            _windowManager = windowManager;
            _eventBus = eventBus;
            _assetService = assetService;
            _viewModel = viewModel;
            
            DataContext = _viewModel;
            _logger.LogInformation($"DataContext set to CoverageViewModel with {_viewModel.CoverageItems?.Count ?? 0} items");
            
            InitializeWindow();
        }

        private void InitializeWindow()
        {
            _logger.LogDebug("Initializing CoverageOverlay window properties");
            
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
            
            _logger.LogInformation($"CoverageOverlay initialized: Size={Width}x{Height}, Position=({Left},{Top}), Visibility={Visibility}");
            
            // Hook up loaded event
            this.Loaded += OnWindowLoaded;
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            _logger.LogInformation("CoverageOverlay window loaded event fired");
            
            // Apply Win32 flags to prevent focus stealing
            Win32Helper.SetupOverlayWindow(this, clickThrough: false);
            
            // Trigger hydration to restore state if available
            _viewModel?.Hydrate();
            
            _logger.LogInformation($"CoverageOverlay fully loaded and configured with hydration - DataContext items: {(_viewModel?.CoverageItems?.Count ?? 0)}");
            
            // Log binding status
            var itemsControl = this.FindName("CoverageItemsControl") as System.Windows.Controls.ItemsControl;
            if (itemsControl != null)
            {
                _logger.LogDebug($"ItemsControl found, ItemsSource has {itemsControl.Items.Count} items");
            }
            else
            {
                _logger.LogWarning("ItemsControl 'CoverageItemsControl' not found in XAML");
            }
        }
        
        private void OnCategoryMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            try
            {
                var border = sender as Border;
                var coverageItem = border?.Tag as CoverageItemViewModel;
                
                if (coverageItem != null && !string.IsNullOrEmpty(coverageItem.CardNames))
                {
                    _logger.LogDebug($"Mouse entered category: {coverageItem.CategoryId}");
                    
                    // Parse card names from the comma-separated string
                    var cardNames = coverageItem.CardNames
                        .Split(',')
                        .Select(c => c.Trim())
                        .Where(c => !string.IsNullOrEmpty(c))
                        .Select(c => 
                        {
                            // Remove quantity suffix like " x2"
                            var xIndex = c.LastIndexOf(" x");
                            return xIndex > 0 ? c.Substring(0, xIndex) : c;
                        })
                        .ToList();
                    
                    // Publish hover event
                    _eventBus.Publish(new CategoryHoveredEvent(
                        coverageItem.CategoryId,
                        cardNames,
                        coverageItem.Title
                    ));
                    
                    _logger.LogInformation($"Published CategoryHoveredEvent for {coverageItem.CategoryId} with {cardNames.Count} cards");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle category mouse enter");
            }
        }
        
        private void OnCategoryMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            try
            {
                var border = sender as Border;
                var coverageItem = border?.Tag as CoverageItemViewModel;
                
                if (coverageItem != null)
                {
                    _logger.LogDebug($"Mouse left category: {coverageItem.CategoryId}");
                    
                    // Publish unhover event
                    _eventBus.Publish(new CategoryUnhoveredEvent(coverageItem.CategoryId));
                    
                    _logger.LogInformation($"Published CategoryUnhoveredEvent for {coverageItem.CategoryId}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle category mouse leave");
            }
        }
    }
}