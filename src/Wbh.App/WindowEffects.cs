using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;
using Wbh.Core;

namespace Wbh.App
{
    /// <summary>Small Windows 11 window touches that WPF does not offer itself.</summary>
    internal static class WindowEffects
    {
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwcpRound = 2;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>Gives a frameless window the standard Windows 11 rounded corners. Older Windows ignores it.</summary>
        public static void RoundCorners(Window window)
        {
            var round = DwmwcpRound;
            DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, DwmwaWindowCornerPreference, ref round, sizeof(int));
        }

        /// <summary>Makes the system title bar dark or light to match the application palette.</summary>
        public static void UseDarkTitleBar(Window window, bool dark)
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle != IntPtr.Zero)
            {
                var value = dark ? 1 : 0;
                DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref value, sizeof(int));
            }
        }
    }

    /// <summary>
    /// Start with Windows, through the current user's Run key. The key is the single source of
    /// truth, so the switch in Settings always shows what Windows will really do.
    /// </summary>
    internal sealed class StartupRegistration : IStartupRegistration
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "WorldBusinessHours";

        private static string Command => "\"" + System.Reflection.Assembly.GetEntryAssembly()!.Location + "\"";

        public bool IsEnabled
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    return !string.IsNullOrWhiteSpace(key?.GetValue(ValueName) as string);
                }
            }
        }

        public void SetEnabled(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled)
                {
                    key.SetValue(ValueName, Command);
                }
                else
                {
                    key.DeleteValue(ValueName, false);
                }
            }
        }

        /// <summary>If registered, points the registration at the executable that is running now (it may have been moved).</summary>
        public void RefreshPath()
        {
            if (IsEnabled)
            {
                SetEnabled(true);
            }
        }
    }

    /// <summary>
    /// Lays children out in one row, each as wide as its share of the total weight. Used for the
    /// 24-hour colour bar, where each stretch is as wide as the hours it covers.
    /// </summary>
    internal sealed class WeightedRowPanel : Panel
    {
        public static readonly DependencyProperty WeightProperty = DependencyProperty.RegisterAttached(
            "Weight",
            typeof(double),
            typeof(WeightedRowPanel),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsParentArrange));

        /// <summary>Space between neighbouring children.</summary>
        public double Gap { get; set; } = 2;

        public static double GetWeight(UIElement element) => (double)element.GetValue(WeightProperty);

        public static void SetWeight(UIElement element, double value) => element.SetValue(WeightProperty, value);

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (UIElement child in InternalChildren)
            {
                child.Measure(availableSize);
            }

            return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double total = 0;
            foreach (UIElement child in InternalChildren)
            {
                total += Math.Max(0, GetWeight(child));
            }

            var usable = Math.Max(0, finalSize.Width - Gap * Math.Max(0, InternalChildren.Count - 1));
            double x = 0;
            foreach (UIElement child in InternalChildren)
            {
                var width = total <= 0 ? 0 : usable * Math.Max(0, GetWeight(child)) / total;
                child.Arrange(new Rect(x, 0, width, finalSize.Height));
                x += width + Gap;
            }

            return finalSize;
        }
    }
}
