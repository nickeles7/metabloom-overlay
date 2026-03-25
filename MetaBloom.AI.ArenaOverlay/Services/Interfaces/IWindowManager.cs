using System;
using System.Windows;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Central manager for all overlay windows with unified control
    /// </summary>
    public interface IWindowManager
    {
        // Window Registration
        void RegisterWindow(string windowId, Window window, WindowType type, WindowConfig config = null);
        void UnregisterWindow(string windowId);
        
        // Visibility Control
        void ShowWindow(string windowId);
        void HideWindow(string windowId);
        void ShowAllWindows();
        void HideAllWindows();
        void SetMinimized(bool isMinimized);
        void SetWindowMinimized(string windowId, bool isMinimized);
        void RestoreMinimizedWindows();
        
        // Animation Control - New methods for centralized visibility with animations
        void AnimateShowWindow(string windowId);
        void AnimateHideWindow(string windowId);
        
        // SIMPLIFIED: RequestShowWindow removed - hero winrate uses UpdateHeroWinrateOverlay() with HasThreeActiveHeroes()
        
        // State Management
        void SetGameState(GameState state);
        GameState GetCurrentGameState();
        
        // Z-Order Management
        void UpdateZOrder();
        void BringToFront(string windowId);
        
        // Position Management
        void UpdateWindowPosition(string windowId);
        void SaveWindowPositions();
        void SetUserPositionedWindow(string windowId, bool isUserPositioned);
        void LoadSavedPositions();
        void EnableDragging(string windowId);
        void HandleDragStart(string windowId, Point clickPosition);
        void HandleDragMove(string windowId, Point currentPosition);
        void HandleDragEnd(string windowId);
        
        // Events
        event EventHandler<bool> MinimizedStateChanged;
    }
    
    public enum WindowType
    {
        MainOverlay,      // ChatOverlay - main AI interface
        SecondaryOverlay, // Additional overlays
        Highlight         // Card highlight windows
    }
    
    public enum GameState
    {
        Menu,             // Main menu
        Arena,            // In arena lobby
        DraftInProgress,  // Actively drafting
        GameInProgress,   // Playing a game
        Unknown           // Can't determine state
    }
    
    public enum ZOrderBehavior
    {
        AlwaysTopmost,      // Traditional topmost behavior
        FollowHearthstone,  // Z-order following - moves with Hearthstone
        Normal              // Standard window behavior
    }
    
    public class WindowConfig
    {
        public bool ShowInTaskbar { get; set; } = false;
        public bool AllowsTransparency { get; set; } = true;
        public bool IsClickThrough { get; set; } = false;
        public bool MaintainsPosition { get; set; } = true;
        public bool ShowInAllStates { get; set; } = false;
        public int ZOrderPriority { get; set; } = 0; // Higher = on top
        
        // Z-order behavior configuration
        public ZOrderBehavior ZOrderBehavior { get; set; } = ZOrderBehavior.FollowHearthstone;
        
        // Draggable behavior configuration
        public bool IsDraggable { get; set; } = false;
        public bool PersistPosition { get; set; } = false;
        public double DragHandleHeight { get; set; } = 20; // Top pixels that act as drag handle
        
        // Position config for highlight windows
        public double? RelativeX { get; set; }
        public double? RelativeY { get; set; }
        public double? RelativeWidth { get; set; }
        public double? RelativeHeight { get; set; }
    }
}