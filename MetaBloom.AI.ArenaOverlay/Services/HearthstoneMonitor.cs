using System;
using System.Windows.Threading;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service that monitors for Hearthstone process and window state
    /// </summary>
    public class HearthstoneMonitor : IHearthstoneMonitor, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly ILogger<HearthstoneMonitor> _logger;
        private DispatcherTimer _checkTimer;
        private bool _isRunning;
        private IntPtr _windowHandle;
        
        public bool IsHearthstoneRunning => _isRunning;
        public IntPtr HearthstoneWindowHandle => _windowHandle;
        
        public event EventHandler<HearthstoneStatusChangedEventArgs> StatusChanged;
        
        public HearthstoneMonitor(IEventBus eventBus, ILogger<HearthstoneMonitor> logger)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _logger.LogInformation("HearthstoneMonitor initialized");
        }
        
        public void StartMonitoring()
        {
            if (_checkTimer != null)
            {
                _logger.LogDebug("HearthstoneMonitor already monitoring");
                return;
            }
            
            _logger.LogInformation("Starting Hearthstone monitoring (2-second interval)");
            
            // Check immediately
            CheckHearthstoneStatus();
            
            // Then start timer for periodic checks
            _checkTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(2)
            };
            _checkTimer.Tick += OnTimerTick;
            _checkTimer.Start();
        }
        
        public void StopMonitoring()
        {
            if (_checkTimer == null)
            {
                return;
            }
            
            _logger.LogInformation("Stopping Hearthstone monitoring");
            _checkTimer.Stop();
            _checkTimer.Tick -= OnTimerTick;
            _checkTimer = null;
        }
        
        private void OnTimerTick(object sender, EventArgs e)
        {
            CheckHearthstoneStatus();
        }
        
        private void CheckHearthstoneStatus()
        {
            try
            {
                // FIRST: Check if process is running (more reliable in restricted contexts)
                bool processRunning = Win32Helper.IsHearthstoneProcessRunning();
                
                // SECOND: Try to find window (may fail in Squirrel context)
                var handle = Win32Helper.FindHearthstoneWindow();
                
                // Hearthstone just started (process detected, even if window not found yet)
                if (processRunning && !_isRunning)
                {
                    _logger.LogInformation("Hearthstone process detected! Window handle: {Handle}", 
                        handle != IntPtr.Zero ? handle.ToString() : "not found yet");
                    _isRunning = true;
                    _windowHandle = handle; // May be IntPtr.Zero initially
                    
                    // Fire traditional event
                    StatusChanged?.Invoke(this, new HearthstoneStatusChangedEventArgs(true, handle));
                    
                    // Publish EventBus event for decoupled components
                    // Bootstrap will handle MindVision initialization even if window not found
                    _eventBus.Publish(new HearthstoneDetectedEvent(handle));
                }
                // Hearthstone was closed
                else if (!processRunning && _isRunning)
                {
                    _logger.LogInformation("Hearthstone closed");
                    _isRunning = false;
                    _windowHandle = IntPtr.Zero;
                    
                    // Fire traditional event
                    StatusChanged?.Invoke(this, new HearthstoneStatusChangedEventArgs(false, IntPtr.Zero));
                    
                    // Note: We don't have a HearthstoneClosedEvent yet, can add if needed
                }
                // Update handle if we found it after process was already detected
                else if (processRunning && _isRunning && handle != IntPtr.Zero && _windowHandle != handle)
                {
                    if (_windowHandle == IntPtr.Zero)
                    {
                        _logger.LogInformation("Hearthstone window now available: {Handle}", handle);
                    }
                    else
                    {
                        _logger.LogWarning("Hearthstone window handle changed from {OldHandle} to {NewHandle}", 
                            _windowHandle, handle);
                    }
                    _windowHandle = handle;
                    
                    // Fire events for handle change
                    StatusChanged?.Invoke(this, new HearthstoneStatusChangedEventArgs(true, handle));
                    _eventBus.Publish(new HearthstoneDetectedEvent(handle));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking Hearthstone status");
                // Don't rethrow - per CLAUDE.md rules
            }
        }
        
        public void Dispose()
        {
            StopMonitoring();
        }
    }
}