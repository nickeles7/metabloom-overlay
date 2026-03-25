using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service responsible for managing window z-order relative to Hearthstone
    /// </summary>
    public class ZOrderService : IZOrderService
    {
        private readonly ILogger<ZOrderService> _logger;
        private Dictionary<string, RegisteredWindow> _windows;
        private readonly object _lockObject = new object();
        private IntPtr _lastForegroundWindow = IntPtr.Zero;
        private IntPtr _lastHearthstoneHandle = IntPtr.Zero;

        public ZOrderService(ILogger<ZOrderService> logger)
        {
            _logger = logger;
            _windows = new Dictionary<string, RegisteredWindow>();
        }

        public void SetWindowOrder(Dictionary<string, RegisteredWindow> windows)
        {
            lock (_lockObject)
            {
                _windows = new Dictionary<string, RegisteredWindow>(windows);
            }
            
            _logger.LogDebug("Window order updated with {Count} windows", windows.Count);
        }

        public void UpdateAllWindowZOrder(bool hearthstoneIsForeground, bool hearthstoneMinimized)
        {
            lock (_lockObject)
            {
                if (_windows.Count == 0) return;
                
                // Get current foreground window to implement smart z-order logic
                var foregroundWindow = Win32Helper.GetForegroundWindow();
                var hearthstoneHandle = Win32Helper.FindHearthstoneWindow();
                
                // Enhanced logging for debugging z-order issues
                bool foregroundChanged = foregroundWindow != _lastForegroundWindow;
                bool hearthstoneChanged = hearthstoneHandle != _lastHearthstoneHandle;
                
                if (foregroundChanged || hearthstoneChanged)
                {
                    _logger.LogDebug("Z-Order State Change - Foreground: {ForegroundWindow:X}, Hearthstone: {HearthstoneWindow:X}, HS_Minimized: {IsMinimized}",
                        foregroundWindow.ToInt64(), hearthstoneHandle.ToInt64(), hearthstoneMinimized);
                    
                    _lastForegroundWindow = foregroundWindow;
                    _lastHearthstoneHandle = hearthstoneHandle;
                }
                
                // If Hearthstone is minimized, all windows should be non-topmost
                if (hearthstoneMinimized)
                {
                    foreach (var window in _windows.Values.Where(w => w.IsVisible))
                    {
                        SetWindowTopmost(window.Window, false);
                    }
                    _logger.LogTrace("Hearthstone minimized - all windows set to non-topmost");
                    return;
                }
                
                // Sort windows by z-order priority
                var sortedWindows = _windows.Values
                    .Where(w => w.IsVisible)
                    .OrderBy(w => w.Config.ZOrderPriority)
                    .ToList();
                
                // NEW Z-ORDER FOLLOWING LOGIC: Attach to Hearthstone's z-order level
                bool isHearthstoneForeground = foregroundWindow == hearthstoneHandle && hearthstoneHandle != IntPtr.Zero;
                
                foreach (var registeredWindow in sortedWindows)
                {
                    try
                    {
                        var window = registeredWindow.Window;
                        var overlayHandle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                        string zOrderReason = "";
                        
                        // Apply z-order behavior based on window configuration
                        switch (registeredWindow.Config.ZOrderBehavior)
                        {
                            case ZOrderBehavior.AlwaysTopmost:
                                // Traditional topmost behavior
                                SetWindowTopmost(window, true);
                                zOrderReason = "AlwaysTopmost behavior";
                                break;
                                
                            case ZOrderBehavior.FollowHearthstone:
                                // Z-order following behavior - window moves with Hearthstone
                                if (hearthstoneHandle != IntPtr.Zero)
                                {
                                    // First, ensure window is NOT topmost
                                    SetWindowTopmost(window, false);
                                    
                                    // Then position it directly above Hearthstone
                                    Win32Helper.PositionAboveWindow(overlayHandle, hearthstoneHandle);
                                    
                                    zOrderReason = isHearthstoneForeground ? 
                                        "FollowHearthstone: HS foreground" : 
                                        "FollowHearthstone: HS background";
                                }
                                else
                                {
                                    // Hearthstone not found - set to normal
                                    SetWindowTopmost(window, false);
                                    zOrderReason = "FollowHearthstone: HS not found";
                                }
                                break;
                                
                            case ZOrderBehavior.Normal:
                                // Standard window behavior - never topmost
                                SetWindowTopmost(window, false);
                                zOrderReason = "Normal window behavior";
                                break;
                        }
                        
                        if (foregroundChanged || hearthstoneChanged)
                        {
                            _logger.LogDebug("Window {WindowId} ({Type}) - Z-Order: {Reason}",
                                registeredWindow.Id, registeredWindow.Type, zOrderReason);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error updating z-order for window {WindowId} ({Type})", 
                            registeredWindow.Id, registeredWindow.Type);
                        
                        // Error recovery: Try to set window to safe state (non-topmost)
                        try
                        {
                            SetWindowTopmost(registeredWindow.Window, false);
                        }
                        catch (Exception recoveryEx)
                        {
                            _logger.LogError(recoveryEx, "Failed to recover window {WindowId} to safe state", registeredWindow.Id);
                        }
                    }
                }
                
                // Ensure proper stacking order among overlay windows
                if (isHearthstoneForeground)
                {
                    ApplyStackingOrder(sortedWindows);
                }
                
                _logger.LogTrace("Z-order updated - Hearthstone foreground: {IsForeground}, Windows processed: {Count}", 
                    isHearthstoneForeground, sortedWindows.Count);
            }
        }

        public void EnsureAboveHearthstone(Window window)
        {
            if (window == null || !window.IsVisible) return;
            
            var hearthstoneHandle = Win32Helper.FindHearthstoneWindow();
            if (hearthstoneHandle == IntPtr.Zero) return;
            
            // NEW: Use z-order following instead of topmost
            var overlayHandle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            
            // Ensure NOT topmost first
            SetWindowTopmost(window, false);
            
            // Position directly above Hearthstone
            Win32Helper.PositionAboveWindow(overlayHandle, hearthstoneHandle);
        }

        public void BringToFront(string windowId, Dictionary<string, RegisteredWindow> windows)
        {
            lock (_lockObject)
            {
                if (!windows.ContainsKey(windowId)) return;
                
                var targetWindow = windows[windowId];
                if (!targetWindow.IsVisible) return;
                
                // Get all visible windows of same or lower priority
                var relevantWindows = windows.Values
                    .Where(w => w.IsVisible && w.Id != windowId && 
                           w.Config.ZOrderPriority <= targetWindow.Config.ZOrderPriority)
                    .OrderBy(w => w.Config.ZOrderPriority)
                    .ToList();
                
                // Apply z-order with target window on top
                foreach (var window in relevantWindows)
                {
                    var hwnd = new System.Windows.Interop.WindowInteropHelper(window.Window).Handle;
                    Win32Helper.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                        Win32Helper.SWP_NOMOVE | Win32Helper.SWP_NOSIZE | Win32Helper.SWP_NOACTIVATE);
                }
                
                // Bring target to top
                var targetHwnd = new System.Windows.Interop.WindowInteropHelper(targetWindow.Window).Handle;
                Win32Helper.SetWindowPos(targetHwnd, IntPtr.Zero, 0, 0, 0, 0,
                    Win32Helper.SWP_NOMOVE | Win32Helper.SWP_NOSIZE | Win32Helper.SWP_NOACTIVATE);
                
                _logger.LogDebug("Brought window {WindowId} to front", windowId);
            }
        }

        private void SetWindowTopmost(Window window, bool topmost)
        {
            if (window == null) return;
            
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (window.Topmost != topmost)
                {
                    window.Topmost = topmost;
                    Win32Helper.SetTopmost(window, topmost);
                    
                    _logger.LogTrace("Set window {WindowType} topmost: {Topmost}", 
                        window.GetType().Name, topmost);
                }
            });
        }

        private void PositionAboveHearthstone(Window overlayWindow, IntPtr hearthstoneHandle)
        {
            try
            {
                var overlayHwnd = new System.Windows.Interop.WindowInteropHelper(overlayWindow).Handle;
                
                // NEW: Use the z-order following approach
                // First ensure it's not topmost
                SetWindowTopmost(overlayWindow, false);
                
                // Then position directly above Hearthstone
                Win32Helper.PositionAboveWindow(overlayHwnd, hearthstoneHandle);
                
                _logger.LogTrace("Positioned overlay directly above Hearthstone using z-order following");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to position overlay above Hearthstone");
                
                // Fallback: Keep window non-topmost rather than making it topmost
                try
                {
                    SetWindowTopmost(overlayWindow, false);
                    _logger.LogDebug("Fallback: Kept overlay non-topmost after positioning failure");
                }
                catch (Exception fallbackEx)
                {
                    _logger.LogError(fallbackEx, "Fallback non-topmost setting also failed");
                }
            }
        }

        private void ApplyStackingOrder(List<RegisteredWindow> sortedWindows)
        {
            // Apply stacking order from lowest to highest priority
            // This ensures higher priority windows are on top
            foreach (var window in sortedWindows)
            {
                var hwnd = new System.Windows.Interop.WindowInteropHelper(window.Window).Handle;
                Win32Helper.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                    Win32Helper.SWP_NOMOVE | Win32Helper.SWP_NOSIZE | Win32Helper.SWP_NOACTIVATE);
            }
        }
    }
}