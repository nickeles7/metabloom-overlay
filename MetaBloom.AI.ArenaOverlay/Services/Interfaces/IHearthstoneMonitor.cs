using System;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for monitoring Hearthstone process and window state
    /// </summary>
    public interface IHearthstoneMonitor
    {
        /// <summary>
        /// Gets whether Hearthstone is currently running
        /// </summary>
        bool IsHearthstoneRunning { get; }
        
        /// <summary>
        /// Gets the window handle of Hearthstone if running
        /// </summary>
        IntPtr HearthstoneWindowHandle { get; }
        
        /// <summary>
        /// Event fired when Hearthstone status changes
        /// </summary>
        event EventHandler<HearthstoneStatusChangedEventArgs> StatusChanged;
        
        /// <summary>
        /// Start monitoring for Hearthstone
        /// </summary>
        void StartMonitoring();
        
        /// <summary>
        /// Stop monitoring for Hearthstone
        /// </summary>
        void StopMonitoring();
    }
    
    /// <summary>
    /// Event args for Hearthstone status changes
    /// </summary>
    public class HearthstoneStatusChangedEventArgs : EventArgs
    {
        /// <summary>
        /// Whether Hearthstone is now running
        /// </summary>
        public bool IsRunning { get; set; }
        
        /// <summary>
        /// The window handle if running, IntPtr.Zero otherwise
        /// </summary>
        public IntPtr WindowHandle { get; set; }
        
        public HearthstoneStatusChangedEventArgs(bool isRunning, IntPtr windowHandle)
        {
            IsRunning = isRunning;
            WindowHandle = windowHandle;
        }
    }
}