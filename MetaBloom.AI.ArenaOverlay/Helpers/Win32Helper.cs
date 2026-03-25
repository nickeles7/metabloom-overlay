using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MetaBloom.AI.ArenaOverlay.Helpers
{
    public static class Win32Helper
    {
        #region Constants
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TRANSPARENT = 0x00000020;
        const int WS_EX_LAYERED = 0x00080000;
        const int WS_EX_NOACTIVATE = unchecked((int)0x08000000);
        const int WS_EX_TOOLWINDOW = 0x00000080;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        #endregion

        #region DLL Imports
        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        
        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        
        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);
        
        [DllImport("user32.dll")]
        static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        
        [DllImport("user32.dll")]
        static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
        
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);
        
        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        
        const uint GW_HWNDPREV = 3;  // Get window above in z-order
        
        // Window event constants for minimize/restore detection
        public const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
        public const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;
        const uint WINEVENT_OUTOFCONTEXT = 0;
        #endregion

        #region Structs
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X, Y;
        }
        #endregion

        #region Delegates
        public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType,
            IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);
        #endregion

        #region Public Methods
        public static void MakeClickThrough(Window wpfWindow, bool clickThrough = true)
        {
            var hwnd = new WindowInteropHelper(wpfWindow).Handle;
            var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            
            if (clickThrough)
                SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT);
            else
                SetWindowLong(hwnd, GWL_EXSTYLE, exStyle & ~WS_EX_TRANSPARENT);
        }

        public static void SetTopmost(Window wpfWindow, bool topmost)
        {
            var hwnd = new WindowInteropHelper(wpfWindow).Handle;
            SetWindowPos(hwnd, topmost ? HWND_TOPMOST : HWND_NOTOPMOST,
                0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        /// <summary>
        /// Sets up window for overlay use - like HDT does
        /// Makes window non-activatable, tool window, and optionally click-through
        /// </summary>
        public static void SetupOverlayWindow(Window wpfWindow, bool clickThrough = false)
        {
            var hwnd = new WindowInteropHelper(wpfWindow).Handle;
            var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            
            // Add WS_EX_NOACTIVATE - window never gets activated/focused
            // Add WS_EX_TOOLWINDOW - doesn't appear in taskbar
            // Add WS_EX_LAYERED - enables transparency
            exStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_LAYERED;
            
            // Optionally add click-through
            if (clickThrough)
                exStyle |= WS_EX_TRANSPARENT;
                
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        public static void SetWindowAbove(Window wpfWindow, IntPtr aboveHwnd)
        {
            var hwnd = new WindowInteropHelper(wpfWindow).Handle;
            // Place window directly above the specified window
            SetWindowPos(hwnd, aboveHwnd,
                0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        /// <summary>
        /// Positions overlay directly above target window in z-order (HDT-style)
        /// This makes overlay follow target's z-order position
        /// </summary>
        public static void PositionAboveWindow(IntPtr overlayHwnd, IntPtr targetHwnd)
        {
            // Get the window that's currently above Hearthstone in z-order
            IntPtr windowAboveHS = GetWindow(targetHwnd, GW_HWNDPREV);
            
            if (windowAboveHS != IntPtr.Zero)
            {
                // Position our overlay after the window that's above Hearthstone
                // This puts us between that window and Hearthstone
                SetWindowPos(overlayHwnd, windowAboveHS,
                    0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            else
            {
                // Hearthstone is at the top, position at HWND_TOP
                SetWindowPos(overlayHwnd, IntPtr.Zero,
                    0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
        }

        public static IntPtr FindHearthstoneWindow()
        {
            // Try multiple methods to find Hearthstone
            // IMPORTANT: Some systems require BOTH class name AND window title
            IntPtr hwnd = FindWindow("UnityWndClass", "Hearthstone");
            if (hwnd != IntPtr.Zero) return hwnd;
            
            // Fallback: Try with just class name (works on some systems)
            hwnd = FindWindow("UnityWndClass", null);
            if (hwnd != IntPtr.Zero) return hwnd;
            
            // Fallback: Try with just window title
            hwnd = FindWindow(null, "Hearthstone");
            if (hwnd != IntPtr.Zero) return hwnd;
            
            // Try beta version
            hwnd = FindWindow("UnityWndClass", "Hearthstone Beta");
            if (hwnd != IntPtr.Zero) return hwnd;
            
            hwnd = FindWindow(null, "Hearthstone Beta");
            if (hwnd != IntPtr.Zero) return hwnd;
            
            // Try Chinese version
            hwnd = FindWindow(null, "炉石传说");
            if (hwnd != IntPtr.Zero) return hwnd;
            
            // Last resort: Try process-based detection
            var process = System.Diagnostics.Process.GetProcessesByName("Hearthstone").FirstOrDefault();
            if (process != null && process.MainWindowHandle != IntPtr.Zero)
            {
                return process.MainWindowHandle;
            }
            
            return IntPtr.Zero;
        }

        public static RECT GetWindowClientRect(IntPtr hwnd)
        {
            GetClientRect(hwnd, out RECT clientRect);
            POINT topLeft = new POINT { X = clientRect.Left, Y = clientRect.Top };
            ClientToScreen(hwnd, ref topLeft);
            
            return new RECT
            {
                Left = topLeft.X,
                Top = topLeft.Y,
                Right = topLeft.X + clientRect.Width,
                Bottom = topLeft.Y + clientRect.Height
            };
        }

        public static bool IsHearthstoneForeground()
        {
            var foreground = GetForegroundWindow();
            var hearthstone = FindHearthstoneWindow();
            return foreground == hearthstone && hearthstone != IntPtr.Zero;
        }

        public static double GetDpiScale(IntPtr hwnd)
        {
            try
            {
                var monitor = MonitorFromWindow(hwnd, 2); // MONITOR_DEFAULTTONEAREST
                GetDpiForMonitor(monitor, 0, out uint dpiX, out uint dpiY);
                return dpiX / 96.0;
            }
            catch
            {
                return 1.0; // Default DPI
            }
        }

        public static IntPtr SetupWindowEventHook(WinEventDelegate callback)
        {
            const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
            const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
            
            return SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_OBJECT_LOCATIONCHANGE,
                IntPtr.Zero, callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        }
        
        public static IntPtr SetupMinimizeEventHook(WinEventDelegate callback)
        {
            // Hook specifically for minimize/restore events
            return SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND,
                IntPtr.Zero, callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        }
        
        public static IntPtr SetupMinimizeEventHookForProcess(WinEventDelegate callback, uint processId)
        {
            // Hook minimize/restore events for a specific process
            return SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND,
                IntPtr.Zero, callback, processId, 0, WINEVENT_OUTOFCONTEXT);
        }
        
        public static uint GetHearthstoneProcessId()
        {
            var hwnd = FindHearthstoneWindow();
            if (hwnd != IntPtr.Zero)
            {
                GetWindowThreadProcessId(hwnd, out uint processId);
                return processId;
            }
            return 0;
        }
        
        /// <summary>
        /// Checks if Hearthstone process is running.
        /// This is more reliable than FindWindow in restricted contexts.
        /// </summary>
        public static bool IsHearthstoneProcessRunning()
        {
            try
            {
                // Check for Hearthstone process (name without .exe)
                var processes = Process.GetProcessesByName("Hearthstone");
                if (processes.Length > 0)
                {
                    // Log first process info for debugging
                    var firstProcess = processes[0];
                    System.Diagnostics.Debug.WriteLine($"Found Hearthstone.exe - PID: {firstProcess.Id}, MainWindowTitle: '{firstProcess.MainWindowTitle}'");
                    return true;
                }
                
                // Also check if window exists as fallback (some systems may have different process names)
                var hwnd = FindHearthstoneWindow();
                if (hwnd != IntPtr.Zero)
                {
                    System.Diagnostics.Debug.WriteLine("Hearthstone process not found by name, but window exists");
                    return true;
                }
                
                return false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error checking Hearthstone process: {ex.Message}");
                // If we can't check processes, fall back to false
                return false;
            }
        }
        
        public static bool IsHearthstoneMinimized()
        {
            var hwnd = FindHearthstoneWindow();
            return hwnd != IntPtr.Zero && IsIconic(hwnd);
        }
        
        public static RECT GetHearthstoneWindowRect()
        {
            var hwnd = FindHearthstoneWindow();
            if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out RECT rect))
            {
                return rect;
            }
            return new RECT();
        }
        #endregion
    }
}
