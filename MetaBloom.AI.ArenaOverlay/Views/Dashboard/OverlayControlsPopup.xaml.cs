using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views.Dashboard
{
    /// <summary>
    /// Popup window for controlling overlay visibility
    /// </summary>
    public partial class OverlayControlsPopup : Window
    {
        private readonly IWindowManager _windowManager;
        private readonly ILogger _logger;
        private Point _dragOffset;
        private bool _isDragging;

        public OverlayControlsPopup(IWindowManager windowManager, ILogger logger)
        {
            InitializeComponent();
            
            _windowManager = windowManager ?? throw new ArgumentNullException(nameof(windowManager));
            _logger = logger;
            
            // Enable dragging from header
            MouseDown += OnMouseDown;
            MouseMove += OnMouseMove;
            MouseUp += OnMouseUp;
            
            // Better closing behavior - only close on explicit user action
            // NO auto-close handlers - only manual close via X button or Escape key
            
            // Add Escape key handler for closing
            PreviewKeyDown += OnPreviewKeyDown;
            
            // REMOVED Deactivated handler - it was closing when clicking checkboxes
            // Users must explicitly close via X button or Escape key
            
            LoadCurrentStates();
            
            _logger?.LogDebug("OverlayControlsPopup initialized");
        }

        private void LoadCurrentStates()
        {
            // In a real implementation, we would query the actual overlay states
            // For now, default to enabled
            ChatOverlayCheckBox.IsChecked = true;
            ScoreOverlayCheckBox.IsChecked = true;
            InteractionOverlayCheckBox.IsChecked = true;
            HeroWinrateOverlayCheckBox.IsChecked = true;
            DeckTrackerOverlayCheckBox.IsChecked = false;
            CoverageOverlayCheckBox.IsChecked = false;
        }

        private void OnOverlayToggled(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox checkBox)
            {
                string overlayId = GetOverlayId(checkBox);
                if (string.IsNullOrEmpty(overlayId))
                    return;
                
                try
                {
                    if (checkBox.IsChecked == true)
                    {
                        _windowManager.ShowWindow(overlayId);
                        _logger?.LogInformation("Enabled overlay: {OverlayId}", overlayId);
                    }
                    else
                    {
                        _windowManager.HideWindow(overlayId);
                        _logger?.LogInformation("Disabled overlay: {OverlayId}", overlayId);
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Error toggling overlay: {OverlayId}", overlayId);
                }
            }
        }

        private string GetOverlayId(CheckBox checkBox)
        {
            return checkBox.Name switch
            {
                "ChatOverlayCheckBox" => "chat_overlay",
                "ScoreOverlayCheckBox" => "score_overlay",
                "InteractionOverlayCheckBox" => "interaction_overlay",
                "HeroWinrateOverlayCheckBox" => "hero_winrate_overlay",
                "DeckTrackerOverlayCheckBox" => "deck_tracker_overlay",
                "CoverageOverlayCheckBox" => "coverage_overlay",
                _ => null
            };
        }

        private void OnResetPositionsClicked(object sender, RoutedEventArgs e)
        {
            try
            {
                // Reset all overlay positions to defaults
                _windowManager.LoadSavedPositions(); // This reloads default positions
                _logger?.LogInformation("Reset overlay positions to defaults");
                
                MessageBox.Show(
                    "Overlay positions have been reset to defaults.", 
                    "Positions Reset", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error resetting overlay positions");
                MessageBox.Show(
                    "Failed to reset overlay positions.", 
                    "Error", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Error);
            }
        }

        private void OnHideAllClicked(object sender, RoutedEventArgs e)
        {
            try
            {
                _windowManager.HideAllWindows();
                
                // Update checkboxes to reflect state
                ChatOverlayCheckBox.IsChecked = false;
                ScoreOverlayCheckBox.IsChecked = false;
                InteractionOverlayCheckBox.IsChecked = false;
                HeroWinrateOverlayCheckBox.IsChecked = false;
                DeckTrackerOverlayCheckBox.IsChecked = false;
                CoverageOverlayCheckBox.IsChecked = false;
                
                _logger?.LogInformation("Hidden all overlays");
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error hiding all overlays");
            }
        }

        private void OnCloseClicked(object sender, RoutedEventArgs e)
        {
            Hide();
        }
        
        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Close on Escape key
            if (e.Key == Key.Escape)
            {
                Hide();
                e.Handled = true;
                _logger?.LogDebug("OverlayControlsPopup closed via Escape key");
            }
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                // Only drag from header area
                var point = e.GetPosition(this);
                if (point.Y < 40) // Header height
                {
                    _isDragging = true;
                    _dragOffset = point;
                    CaptureMouse();
                }
            }
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
            {
                var currentPosition = e.GetPosition(this);
                Left += currentPosition.X - _dragOffset.X;
                Top += currentPosition.Y - _dragOffset.Y;
            }
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDragging)
            {
                _isDragging = false;
                ReleaseMouseCapture();
            }
        }
    }
}