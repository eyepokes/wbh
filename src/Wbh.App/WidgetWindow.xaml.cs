using System;
using System.Windows;
using System.Windows.Input;

namespace Wbh.App
{
    public partial class WidgetWindow : Window
    {
        public WidgetWindow()
        {
            InitializeComponent();
            ContentRendered += (s, e) => MemoryTrimmer.TrimWhenIdle(Dispatcher);
        }

        /// <summary>The user asked for Settings (gear button or menu).</summary>
        public event EventHandler? SettingsRequested;

        /// <summary>The user asked for the expanded view (header button or menu).</summary>
        public event EventHandler? ExpandedRequested;

        /// <summary>The user asked to put the widget away in the tray.</summary>
        public event EventHandler? HideRequested;

        /// <summary>The user asked to end the application.</summary>
        public event EventHandler? ExitRequested;

        /// <summary>The user finished dragging the widget to a new place.</summary>
        public event EventHandler? PositionSettled;

        /// <summary>The user finished resizing the widget.</summary>
        public event EventHandler? SizeSettled;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WindowEffects.RoundCorners(this);

            // WM_EXITSIZEMOVE: sent once when a drag of an edge (or of the window) ends.
            const int exitSizeMove = 0x0232;
            System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle).AddHook(
                (IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    if (message == exitSizeMove)
                    {
                        SizeSettled?.Invoke(this, EventArgs.Empty);
                    }

                    return IntPtr.Zero;
                });
        }

        private void OnHeaderMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                // Returns when the mouse button is released.
                DragMove();
                PositionSettled?.Invoke(this, EventArgs.Empty);
            }
        }

        private void OnSettingsClick(object sender, RoutedEventArgs e)
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnExpandedClick(object sender, RoutedEventArgs e)
        {
            ExpandedRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnHideClick(object sender, RoutedEventArgs e)
        {
            HideRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnExitClick(object sender, RoutedEventArgs e)
        {
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
