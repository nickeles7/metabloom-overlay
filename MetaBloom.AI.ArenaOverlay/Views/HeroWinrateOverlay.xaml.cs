using System;
using System.Windows;
using System.Windows.Controls;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.ViewModels;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views
{
    /// <summary>
    /// Hero winrate overlay window that displays winrates during hero selection
    /// Follows the same pattern as ScoreOverlay for consistency
    /// </summary>
    public partial class HeroWinrateOverlay : Window
    {
        private readonly HeroWinrateViewModel _viewModel;
        private readonly IWindowManager _windowManager;
        private readonly IAssetService _assetService;
        private readonly ILogger<HeroWinrateOverlay> _logger;

        public HeroWinrateOverlay(
            HeroWinrateViewModel viewModel,
            IWindowManager windowManager,
            IAssetService assetService,
            ILogger<HeroWinrateOverlay> logger)
        {
            InitializeComponent();
            
            _viewModel = viewModel;
            _windowManager = windowManager;
            _assetService = assetService;
            _logger = logger;
            
            DataContext = _viewModel;
            
            // Initialize window properties
            InitializeWindow();
            
            _logger.LogInformation("HeroWinrateOverlay initialized");
        }

        private void InitializeWindow()
        {
            try
            {
                // Configure window for overlay (same as ScoreOverlay)
                this.WindowStyle = WindowStyle.None;
                this.AllowsTransparency = true;
                this.ShowInTaskbar = false;
                this.Topmost = false; // WindowManager will handle topmost state
                this.ResizeMode = ResizeMode.NoResize;
                this.IsHitTestVisible = false; // No interaction needed
                
                // WindowManager will handle positioning
                this.Left = 0;
                this.Top = 0;
                
                _logger.LogInformation("HeroWinrateOverlay window initialized");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing HeroWinrateOverlay window");
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // Setup window like ScoreOverlay - with WS_EX_NOACTIVATE so it never steals focus
                Win32Helper.SetupOverlayWindow(this, clickThrough: true);
                
                // Note: clickThrough is true since no interaction needed
                // WS_EX_NOACTIVATE means it won't steal focus from Hearthstone
                
                _logger.LogInformation("HeroWinrateOverlay configured with WS_EX_NOACTIVATE style");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error setting up overlay window styles");
            }
        }

        
        protected override void OnClosed(EventArgs e)
        {
            try
            {
                // Cleanup
                // Note: No event subscriptions to clean up - WindowManager handles visibility
                
                _logger.LogInformation("HeroWinrateOverlay closed");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during HeroWinrateOverlay cleanup");
            }
            
            base.OnClosed(e);
        }
        
        /// <summary>
        /// Future method to update asset images when they become available
        /// </summary>
        public void UpdateAssets(string leftAsset, string centerAsset, string rightAsset)
        {
            // This method will be called when vector assets are ready
            // For now, it's a placeholder for future implementation
            _logger.LogDebug("UpdateAssets called - assets not yet implemented for hero winrate overlay");
        }
    }
}