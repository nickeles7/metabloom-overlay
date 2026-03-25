using System;
using System.Collections.Generic;
using System.Windows;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service responsible for managing window z-order relative to Hearthstone
    /// </summary>
    public interface IZOrderService
    {
        /// <summary>
        /// Updates z-order for all registered windows based on Hearthstone state
        /// </summary>
        void UpdateAllWindowZOrder(bool hearthstoneIsForeground, bool hearthstoneMinimized);
        
        /// <summary>
        /// Sets z-order for a specific set of windows
        /// </summary>
        void SetWindowOrder(Dictionary<string, RegisteredWindow> windows);
        
        /// <summary>
        /// Ensures a specific window is above Hearthstone
        /// </summary>
        void EnsureAboveHearthstone(Window window);
        
        /// <summary>
        /// Brings a window to the front within the overlay stack
        /// </summary>
        void BringToFront(string windowId, Dictionary<string, RegisteredWindow> windows);
    }
    
    /// <summary>
    /// Represents a window registered with the WindowManager
    /// </summary>
    public class RegisteredWindow
    {
        public string Id { get; set; }
        public Window Window { get; set; }
        public WindowType Type { get; set; }
        public WindowConfig Config { get; set; }
        public DateTime RegisteredAt { get; set; }
        public bool IsVisible { get; set; }
        
        // Position state tracking
        public double LastX { get; set; }
        public double LastY { get; set; }
        public double LastWidth { get; set; }
        public double LastHeight { get; set; }
        
        // Enhanced position management
        public Point? DesiredPosition { get; set; }      // Where window SHOULD be
        public Point? LastValidPosition { get; set; }    // Last known good position
        public int TargetMonitorIndex { get; set; } = -1; // Which monitor it belongs on (-1 = primary)
        public bool PositionValid { get; set; }          // Is current position valid?
        public IntPtr LastHearthstoneHandle { get; set; } // Track HS handle for changes
        public bool IsUserPositioned { get; set; }       // User has manually dragged this window
    }
}