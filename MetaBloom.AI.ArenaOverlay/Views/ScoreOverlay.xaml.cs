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
    /// Score overlay window that displays card scores and win rates
    /// Follows the same pattern as ChatOverlay for consistency
    /// </summary>
    public partial class ScoreOverlay : Window
    {
        private readonly ScoreViewModel _viewModel;
        private readonly IWindowManager _windowManager;
        private readonly ILogger<ScoreOverlay> _logger;

        public ScoreOverlay(
            ScoreViewModel viewModel,
            IWindowManager windowManager,
            ILogger<ScoreOverlay> logger)
        {
            InitializeComponent();
            
            _viewModel = viewModel;
            _windowManager = windowManager;
            _logger = logger;
            
            DataContext = _viewModel;
            
            // Note: Visibility is now controlled by WindowManager, not ViewModel events
            
            // Initialize window properties
            InitializeWindow();
            
            _logger.LogInformation("ScoreOverlay initialized");
        }

        private void InitializeWindow()
        {
            try
            {
                // Configure window for overlay (same as ChatOverlay)
                this.WindowStyle = WindowStyle.None;
                this.AllowsTransparency = true;
                this.ShowInTaskbar = false;
                this.Topmost = false; // WindowManager will handle topmost state
                this.ResizeMode = ResizeMode.NoResize;
                this.IsHitTestVisible = false; // No interaction needed
                
                // WindowManager will handle positioning
                this.Left = 0;
                this.Top = 0;
                
                _logger.LogInformation("ScoreOverlay window initialized");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing ScoreOverlay window");
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // Setup window like ChatOverlay - with WS_EX_NOACTIVATE so it never steals focus
                Win32Helper.SetupOverlayWindow(this, clickThrough: true);
                
                // Note: clickThrough is true since no interaction needed
                // WS_EX_NOACTIVATE means it won't steal focus from Hearthstone
                
                // Initial positioning of pods
                UpdatePodPositions();
                
                // Trigger hydration to restore state if available
                _viewModel?.Hydrate();
                
                _logger.LogInformation("ScoreOverlay configured with WS_EX_NOACTIVATE style and hydration triggered");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error setting up overlay window styles");
            }
        }

        // Removed OnOverlayVisibilityChanged - WindowManager now controls visibility

        // AnimateShow removed - WindowManager.AnimateShowWindow() handles this now

        // AnimateHide removed - WindowManager.AnimateHideWindow() handles this now

        /// <summary>
        /// Handles window size changes to reposition pods based on percentages
        /// </summary>
        private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdatePodPositions();
        }
        
        /// <summary>
        /// Updates the positions of score pods based on percentage of window width
        /// Positions match Hearthstone card locations
        /// </summary>
        private void UpdatePodPositions()
        {
            if (MainCanvas == null || this.ActualWidth <= 0) return;
            
            double windowWidth = this.ActualWidth;
            
            // Position pods at exact Hearthstone card percentages
            // Subtract half the pod width (37.5px) to center on the position
            const double podHalfWidth = 37.5; // 75px / 2
            
            // Left pod at 28.5% from left (22.5% + 6%)
            if (LeftScorePod != null)
            {
                double leftPosition = (windowWidth * 0.285) - podHalfWidth;
                Canvas.SetLeft(LeftScorePod, leftPosition);
            }
            
            // Center pod at 42% from left (36% + 6%)
            if (CenterScorePod != null)
            {
                double centerPosition = (windowWidth * 0.42) - podHalfWidth;
                Canvas.SetLeft(CenterScorePod, centerPosition);
            }
            
            // Right pod at 55.5% from left (49.5% + 6%)
            if (RightScorePod != null)
            {
                double rightPosition = (windowWidth * 0.555) - podHalfWidth;
                Canvas.SetLeft(RightScorePod, rightPosition);
            }
            
            _logger.LogDebug("Pod positions updated for window width: {Width}", windowWidth);
        }
        
        protected override void OnClosed(EventArgs e)
        {
            try
            {
                // Cleanup
                // Note: No event subscriptions to clean up - WindowManager handles visibility
                
                _logger.LogInformation("ScoreOverlay closed");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during ScoreOverlay cleanup");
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
            _logger.LogDebug("UpdateAssets called - assets not yet implemented");
        }
    }
}