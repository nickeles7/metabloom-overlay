using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views.Base
{
    /// <summary>
    /// Base class for all overlay windows that automatically applies standard features
    /// </summary>
    public abstract class BaseOverlay : Window
    {
        protected readonly IWindowManager _windowManager;
        protected readonly IAssetService _assetService;
        protected readonly ILogger _logger;
        
        private bool _isInitialized;

        protected BaseOverlay(
            IWindowManager windowManager,
            IAssetService assetService,
            ILogger logger)
        {
            _windowManager = windowManager ?? throw new ArgumentNullException(nameof(windowManager));
            _assetService = assetService ?? throw new ArgumentNullException(nameof(assetService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            
            // Apply ALL standard overlay settings automatically
            InitializeStandardOverlay();
        }

        private void InitializeStandardOverlay()
        {
            // Standard WPF overlay properties - EVERY overlay needs these
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ShowInTaskbar = false;
            Topmost = false; // WindowManager handles topmost
            ResizeMode = ResizeMode.NoResize;
            Background = Brushes.Transparent;
            
            // Start at 0,0 - WindowManager will reposition
            Left = 0;
            Top = 0;
            
            // Hook up standard events
            Loaded += OnBaseOverlayLoaded;
            Closed += OnBaseOverlayClosed;
            
            _logger.LogDebug($"BaseOverlay initialized for {GetType().Name}");
        }

        private void OnBaseOverlayLoaded(object sender, RoutedEventArgs e)
        {
            if (_isInitialized) return;
            _isInitialized = true;
            
            try
            {
                // Apply Win32 flags for overlay behavior
                // This prevents focus stealing and enables transparency
                Win32Helper.SetupOverlayWindow(this, IsClickThrough);
                
                _logger.LogInformation($"{GetType().Name} configured with WS_EX_NOACTIVATE style, ClickThrough={IsClickThrough}");
                
                // Call derived class initialization
                OnOverlayReady();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error setting up {GetType().Name} overlay window");
            }
        }

        private void OnBaseOverlayClosed(object sender, EventArgs e)
        {
            try
            {
                OnOverlayClosing();
                _logger.LogInformation($"{GetType().Name} closed");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error during {GetType().Name} cleanup");
            }
        }

        /// <summary>
        /// Override to specify if this overlay should be click-through
        /// Default is false (interactive)
        /// </summary>
        protected virtual bool IsClickThrough => false;

        /// <summary>
        /// Called after all standard initialization is complete
        /// Override to add custom initialization
        /// </summary>
        protected abstract void OnOverlayReady();

        /// <summary>
        /// Called before the overlay closes
        /// Override to add cleanup logic
        /// </summary>
        protected virtual void OnOverlayClosing()
        {
            // Default implementation - can be overridden
        }

        /// <summary>
        /// Helper to create standard overlay border with theme
        /// </summary>
        protected Border CreateStandardBorder()
        {
            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x12, 0x12, 0x12)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xD7, 0x00)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5)
            };

            // Add standard drop shadow
            border.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Opacity = 0.7,
                ShadowDepth = 4,
                BlurRadius = 16,
                Color = Colors.Black
            };

            return border;
        }
    }
}