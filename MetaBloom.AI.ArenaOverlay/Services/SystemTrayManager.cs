using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Forms;
using Microsoft.Extensions.Logging;
using Application = System.Windows.Application;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Manages the system tray icon and its interactions with the dashboard
    /// </summary>
    public class SystemTrayManager : IDisposable
    {
        private readonly ILogger<SystemTrayManager> _logger;
        private NotifyIcon _trayIcon;
        private Window _dashboardWindow;
        private ContextMenuStrip _contextMenu;
        private bool _isExiting;

        public SystemTrayManager(ILogger<SystemTrayManager> logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _logger.LogInformation("SystemTrayManager initialized");
        }

        /// <summary>
        /// Initializes the system tray icon and context menu
        /// </summary>
        public void Initialize()
        {
            try
            {
                _logger.LogInformation("Initializing system tray icon");

                // Create context menu
                _contextMenu = new ContextMenuStrip();
                
                // Dashboard item (bold)
                var openItem = new ToolStripMenuItem("Open Dashboard");
                using (var boldFont = new Font(openItem.Font, System.Drawing.FontStyle.Bold))
                {
                    openItem.Font = boldFont;
                }
                openItem.Click += OnOpenDashboard;
                
                var separator1 = new ToolStripSeparator();
                
                // Open App Folder - SIMPLE solution for finding logs
                var openAppFolderItem = new ToolStripMenuItem("Open App Folder (Logs)");
                openAppFolderItem.Click += (s, e) =>
                {
                    try
                    {
                        Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory);
                        _logger.LogInformation("Opened app folder: {Path}", AppDomain.CurrentDomain.BaseDirectory);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to open app folder");
                    }
                };
                
                var separator2 = new ToolStripSeparator();
                
                var exitItem = new ToolStripMenuItem("Exit");
                exitItem.Click += OnExit;

                _contextMenu.Items.AddRange(new ToolStripItem[] 
                { 
                    openItem, 
                    separator1,
                    openAppFolderItem,
                    separator2, 
                    exitItem 
                });

                // Create tray icon
                _trayIcon = new NotifyIcon
                {
                    Icon = GetApplicationIcon(),
                    Text = "MetaBloom Arena Assistant",
                    ContextMenuStrip = _contextMenu,
                    Visible = true
                };

                // Double-click to open dashboard
                _trayIcon.DoubleClick += OnOpenDashboard;

                _logger.LogInformation("System tray icon initialized successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize system tray icon");
            }
        }

        /// <summary>
        /// Sets the dashboard window reference for show/hide control
        /// </summary>
        public void SetDashboardWindow(Window dashboard)
        {
            _dashboardWindow = dashboard;
            
            if (_dashboardWindow != null)
            {
                // Subscribe to dashboard events
                _dashboardWindow.Closing += OnDashboardClosing;
                _dashboardWindow.StateChanged += OnDashboardStateChanged;
            }
        }

        /// <summary>
        /// Shows a balloon notification in the system tray
        /// </summary>
        public void ShowNotification(string title, string message, ToolTipIcon icon = ToolTipIcon.Info)
        {
            if (_trayIcon != null)
            {
                _trayIcon.ShowBalloonTip(3000, title, message, icon);
            }
        }

        /// <summary>
        /// Updates the tray icon tooltip text
        /// </summary>
        public void UpdateTooltip(string status)
        {
            if (_trayIcon != null)
            {
                _trayIcon.Text = $"MetaBloom Arena Assistant\n{status}";
            }
        }

        private void OnOpenDashboard(object sender, EventArgs e)
        {
            if (_dashboardWindow == null)
            {
                _logger.LogWarning("Dashboard window reference not set");
                return;
            }

            try
            {
                _logger.LogDebug("Opening dashboard from system tray");

                // Show and activate the dashboard
                _dashboardWindow.Show();
                
                // Restore if minimized
                if (_dashboardWindow.WindowState == WindowState.Minimized)
                {
                    _dashboardWindow.WindowState = WindowState.Normal;
                }

                // Bring to front
                _dashboardWindow.Activate();
                _dashboardWindow.Topmost = true;  // Temporarily bring to top
                _dashboardWindow.Topmost = false; // Then allow normal z-order
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error opening dashboard");
            }
        }

        private void OnDashboardClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // If we're not exiting the application, just hide the dashboard
            if (!_isExiting)
            {
                e.Cancel = true; // Cancel the close
                _dashboardWindow.Hide(); // Hide instead
                
                // No notification needed - users know they minimized it
                
                _logger.LogInformation("Dashboard hidden to system tray");
            }
        }

        private void OnDashboardStateChanged(object sender, EventArgs e)
        {
            // Handle minimize to tray
            if (_dashboardWindow.WindowState == WindowState.Minimized)
            {
                _dashboardWindow.Hide();
                _logger.LogDebug("Dashboard minimized to tray");
            }
        }

        private void OnExit(object sender, EventArgs e)
        {
            _logger.LogInformation("Exit requested from system tray");
            
            _isExiting = true;
            
            // Shutdown the application
            Application.Current?.Shutdown();
        }

        private Icon GetApplicationIcon()
        {
            try
            {
                // Try to load MetaBloom icon from application directory
                var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MetaBloom.ico");
                if (File.Exists(iconPath))
                {
                    _logger.LogDebug("Loading MetaBloom icon from: {IconPath}", iconPath);
                    return new Icon(iconPath);
                }
                
                _logger.LogWarning("MetaBloom.ico not found at {IconPath}, using default", iconPath);
                return SystemIcons.Application;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load application icon, using default");
                return SystemIcons.Application;
            }
        }

        public void Dispose()
        {
            _logger.LogDebug("Disposing SystemTrayManager");
            
            if (_dashboardWindow != null)
            {
                _dashboardWindow.Closing -= OnDashboardClosing;
                _dashboardWindow.StateChanged -= OnDashboardStateChanged;
            }
            
            _contextMenu?.Dispose();
            
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
        }
    }
}