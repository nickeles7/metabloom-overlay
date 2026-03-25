using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.ViewModels;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views
{
    /// <summary>
    /// User interaction overlay providing additional control during draft with asset support
    /// </summary>
    public partial class InteractionOverlay : Window
    {
        private readonly IWindowManager _windowManager;
        private readonly IAssetService _assetService;
        private readonly ILogger<InteractionOverlay> _logger;
        private readonly InteractionViewModel _viewModel;
        // Dragging is now handled by WindowManager's universal dragging system

        public InteractionOverlay(
            IWindowManager windowManager,
            IAssetService assetService,
            ILogger<InteractionOverlay> logger,
            InteractionViewModel viewModel)
        {
            InitializeComponent();
            _windowManager = windowManager;
            _assetService = assetService;
            _logger = logger;
            _viewModel = viewModel;
            
            DataContext = _viewModel;
            
            InitializeWindow();
            SubscribeToViewModelEvents();
        }

        private void InitializeWindow()
        {
            // Configure window for overlay
            this.WindowStyle = WindowStyle.None;
            this.AllowsTransparency = true;
            this.ShowInTaskbar = false;
            this.Topmost = false; // WindowManager handles this
            this.ResizeMode = ResizeMode.NoResize;
            
            // Start at default position (will be positioned by WindowManager)
            // Position based on Figma reference - under hero portrait
            this.Left = 0;
            this.Top = 0;
            
            _logger.LogInformation("InteractionOverlay window initialized with asset support");
        }

        private void SubscribeToViewModelEvents()
        {
            _viewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(InteractionViewModel.IsReAnalyzing))
                {
                    Dispatcher.Invoke(() =>
                    {
                        if (_viewModel.IsReAnalyzing)
                        {
                            // Start spinning animation when re-analyzing
                            StartSpinAnimation();
                            ReAnalyzeButton.IsEnabled = false;
                        }
                        else
                        {
                            // Stop spinning animation when done
                            StopSpinAnimation();
                            // Button enable state controlled by ViewModel
                            ReAnalyzeButton.IsEnabled = _viewModel.CanReAnalyze;
                        }
                    });
                }
                else if (e.PropertyName == nameof(InteractionViewModel.CanReAnalyze))
                {
                    Dispatcher.Invoke(() =>
                    {
                        ReAnalyzeButton.IsEnabled = _viewModel.CanReAnalyze;
                    });
                }
                else if (e.PropertyName == nameof(InteractionViewModel.ButtonText))
                {
                    // Button text now bound via binding, no need to update manually
                }
            };
        }
        
        private void StartSpinAnimation()
        {
            var spinAnimation = this.FindResource("SpinAnimation") as Storyboard;
            if (spinAnimation != null)
            {
                spinAnimation.Begin();
                _logger.LogDebug("Started spin animation for re-analyze button");
            }
        }
        
        private void StopSpinAnimation()
        {
            var spinAnimation = this.FindResource("SpinAnimation") as Storyboard;
            if (spinAnimation != null)
            {
                spinAnimation.Stop();
                _logger.LogDebug("Stopped spin animation for re-analyze button");
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            // CRITICAL: Prevent focus stealing
            Helpers.Win32Helper.SetupOverlayWindow(this);
            
            // Initial positioning of buttons following ScoreOverlay pattern
            UpdateButtonPositions();
            
            _logger.LogInformation("InteractionOverlay window configured with dynamic button positioning");
        }
        
        /// <summary>
        /// Updates button positions based on percentage of container width
        /// Following ScoreOverlay's dynamic positioning pattern
        /// </summary>
        private void UpdateButtonPositions()
        {
            if (ButtonCanvas == null) return;
            
            // The image container is now 120x80 (space for 2x 40px buttons + spacing)
            const double containerWidth = 120.0;
            const double containerHeight = 80.0;
            
            // 6% padding on outer edges (4% + 2% extra as requested)
            const double outerPaddingPercent = 0.06;
            const double outerPaddingX = containerWidth * outerPaddingPercent;  // 7.2px (~7px)
            const double paddingY = containerHeight * 0.04; // 3.2px (~3px) for vertical
            
            // Buttons are now 40x40 (half of 80px height)
            const double buttonSize = 40.0;
            
            // Reduced spacing between buttons (was 10px, now less)
            const double spacing = 4.0; // Much smaller gap between buttons
            
            // Position Re-Analyze button on the left with more outer padding
            if (ReAnalyzeButtonContainer != null)
            {
                // Left button: outer padding + frame decoration
                double reAnalyzeLeft = outerPaddingX + 8; // ~7px padding + 8px for frame = ~15px from left edge
                double buttonTop = (containerHeight - buttonSize) / 2; // Center vertically (20px from top/bottom)
                
                Canvas.SetLeft(ReAnalyzeButtonContainer, reAnalyzeLeft);
                Canvas.SetTop(ReAnalyzeButtonContainer, buttonTop);
                
                _logger.LogDebug("Re-Analyze button positioned at Left: {Left}, Top: {Top}", reAnalyzeLeft, buttonTop);
            }
            
            // Position Simulation button on the right with reduced inner spacing
            if (SimulationButtonContainer != null)
            {
                // Right button: position of first button + button width + small spacing
                double simulationLeft = outerPaddingX + 8 + buttonSize + spacing; // ~15 + 40 + 4 = ~59px
                double buttonTop = (containerHeight - buttonSize) / 2;
                
                Canvas.SetLeft(SimulationButtonContainer, simulationLeft);
                Canvas.SetTop(SimulationButtonContainer, buttonTop);
                
                _logger.LogDebug("Simulation button positioned at Left: {Left}, Top: {Top}", simulationLeft, buttonTop);
            }
            
            // Position Bug Report button in top-right corner
            if (BugButtonContainer != null)
            {
                // Position in top-right with outer padding
                double bugLeft = containerWidth - 24 - outerPaddingX - 3; // 24px button width, outer padding, small margin
                double bugTop = paddingY + 2; // Small padding from top
                
                Canvas.SetLeft(BugButtonContainer, bugLeft);
                Canvas.SetTop(BugButtonContainer, bugTop);
                
                _logger.LogDebug("Bug button positioned at Left: {Left}, Top: {Top}", bugLeft, bugTop);
            }
        }

        // Dragging support is now handled by WindowManager
        // The WindowManager's universal dragging system provides:
        // - Automatic drag handle detection (top 20px)
        // - Position validation
        // - Position persistence to Settings/window_positions.json
        // - Recovery of saved positions on app restart

        private void ReAnalyzeButton_Click(object sender, RoutedEventArgs e)
        {
            _logger.LogInformation("Re-Analyze button clicked");
            
            // Let the ViewModel handle the actual re-analysis request
            _viewModel.RequestReAnalysis();
        }
        
        private void ButtonImageClickArea_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_viewModel.CanReAnalyze)
            {
                _logger.LogInformation("Button image clicked - triggering re-analysis");
                _viewModel.RequestReAnalysis();
            }
        }
        
        private void PlaceholderButton_Click(object sender, RoutedEventArgs e)
        {
            _logger.LogInformation("Placeholder/Simulation button clicked");
            _viewModel.TogglePlaceholderButtonMode();
        }
        
        private void PlaceholderButtonClickArea_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _logger.LogInformation("Placeholder/Simulation button image clicked");
            _viewModel.TogglePlaceholderButtonMode();
        }
        
        private void ReportBugButton_Click(object sender, RoutedEventArgs e)
        {
            _logger.LogInformation("Report bug button clicked");
            _viewModel.ReportBug();
        }
        
        /// <summary>
        /// Handles window size changes to reposition buttons if needed
        /// Following ScoreOverlay's responsive pattern
        /// </summary>
        private void OnWindowSizeChanged(object sender, System.Windows.SizeChangedEventArgs e)
        {
            // Re-position buttons if window size changes
            // This ensures buttons stay properly positioned even if container changes
            UpdateButtonPositions();
            
            _logger.LogDebug("Window size changed to {Width}x{Height}, repositioning buttons", 
                e.NewSize.Width, e.NewSize.Height);
        }
    }
}