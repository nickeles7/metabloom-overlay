using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views.ControlPanel
{
    public partial class ShellWindow : Window
    {
        private readonly ILogger<ShellWindow> _logger;
        
        public ShellWindow(
            ShellViewModel viewModel,
            ILogger<ShellWindow> logger)
        {
            DataContext = viewModel;
            _logger = logger;
            
            InitializeComponent();
            
            _logger.LogInformation("ShellWindow initialized - empty shell with frameless chrome");
        }

        private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            }
            else
            {
                DragMove();
            }
        }

        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            UpdateMaximizeButton();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected override void OnStateChanged(EventArgs e)
        {
            base.OnStateChanged(e);
            UpdateMaximizeButton();
        }

        private void UpdateMaximizeButton()
        {
            if (MaximizeButton != null)
            {
                MaximizeButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
            }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var hwnd = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_NCHITTEST = 0x0084;
            const int HTCLIENT = 1;
            const int HTLEFT = 10;
            const int HTRIGHT = 11;
            const int HTTOP = 12;
            const int HTTOPLEFT = 13;
            const int HTTOPRIGHT = 14;
            const int HTBOTTOM = 15;
            const int HTBOTTOMLEFT = 16;
            const int HTBOTTOMRIGHT = 17;

            if (msg == WM_NCHITTEST)
            {
                int x = (short)(lParam.ToInt32() & 0xFFFF);
                int y = (short)((lParam.ToInt32() >> 16) & 0xFFFF);
                var point = PointFromScreen(new Point(x, y));

                const int borderThickness = 8;

                if (point.Y <= borderThickness)
                {
                    if (point.X <= borderThickness)
                    {
                        handled = true;
                        return new IntPtr(HTTOPLEFT);
                    }
                    if (point.X >= ActualWidth - borderThickness)
                    {
                        handled = true;
                        return new IntPtr(HTTOPRIGHT);
                    }
                    handled = true;
                    return new IntPtr(HTTOP);
                }

                if (point.Y >= ActualHeight - borderThickness)
                {
                    if (point.X <= borderThickness)
                    {
                        handled = true;
                        return new IntPtr(HTBOTTOMLEFT);
                    }
                    if (point.X >= ActualWidth - borderThickness)
                    {
                        handled = true;
                        return new IntPtr(HTBOTTOMRIGHT);
                    }
                    handled = true;
                    return new IntPtr(HTBOTTOM);
                }

                if (point.X <= borderThickness)
                {
                    handled = true;
                    return new IntPtr(HTLEFT);
                }

                if (point.X >= ActualWidth - borderThickness)
                {
                    handled = true;
                    return new IntPtr(HTRIGHT);
                }
            }

            return IntPtr.Zero;
        }
    }
}