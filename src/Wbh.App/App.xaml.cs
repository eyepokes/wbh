using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Wbh.Core;
using Wbh.Core.ViewModels;

namespace Wbh.App
{
    /// <summary>Composition root: builds the services and the windows by hand, no container.</summary>
    public partial class App : Application
    {
        private SettingsService? _settings;
        private SystemClock? _clock;
        private ZoneClock? _zoneClock;
        private ThemeService? _theme;
        private RefreshScheduler? _scheduler;
        private StartupRegistration? _startup;
        private WidgetWindow? _widgetWindow;
        private WidgetViewModel? _widget;
        private TrayIcon? _tray;
        private bool _exiting;
        private bool? _appliedCompact;
        private ExpandedViewModel? _expanded;
        private ExpandedWindow? _expandedWindow;
        private SettingsViewModel? _settingsViewModel;
        private SettingsWindow? _settingsWindow;

        /// <summary>Where preferences are kept by default: %LOCALAPPDATA%\WorldBusinessHours\settings.json.</summary>
        public static string DefaultSettingsPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WorldBusinessHours",
            "settings.json");

        /// <summary>
        /// The settings file for this run: the one named by "--settings &lt;path&gt;" on the command
        /// line, otherwise the default. A separate file lets the application run on a clean or
        /// portable set of preferences without touching the user's own.
        /// </summary>
        internal static string ResolveSettingsPath(string[] args)
        {
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--settings", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    try
                    {
                        return Path.GetFullPath(args[i + 1]);
                    }
                    catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException)
                    {
                        // Not a usable path; fall back to the default location.
                    }
                }
            }

            return DefaultSettingsPath;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            // The widget repaints about once a minute, so the GPU is not needed. Software
            // rendering keeps the graphics drivers out of the process, which is most of
            // what an idle WPF window otherwise costs in memory.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            base.OnStartup(e);

            _settings = new SettingsService(ResolveSettingsPath(e.Args), CountryCatalog.BuiltIn);
            _theme = new ThemeService(this, _settings);
            _theme.Apply();

            _startup = new StartupRegistration();
            _startup.RefreshPath();

            _clock = new SystemClock();
            _zoneClock = new ZoneClock(_clock);
            var widget = new WidgetViewModel(_clock, _zoneClock, _settings);

            _widget = widget;
            _widgetWindow = new WidgetWindow { DataContext = widget };
            ApplyLayout();
            RestorePosition(_widgetWindow, _settings.Current);
            _settings.Changed += (s, a) => ApplyLayout();
            _widgetWindow.SettingsRequested += (s, a) => ShowSettings();
            _widgetWindow.ExpandedRequested += (s, a) => ShowExpanded();
            _widgetWindow.HideRequested += (s, a) => HideWidget();
            _widgetWindow.ExitRequested += (s, a) => ExitApplication();
            _widgetWindow.PositionSettled += (s, a) => SavePosition();
            _widgetWindow.SizeSettled += (s, a) =>
            {
                SavePosition();
                SaveWidgetSize();
            };
            _widgetWindow.Closing += OnWidgetClosing;

            // Really closing the widget window ends the application, even while Settings is open.
            // Until ExitApplication() is called, a close request only hides it (see OnWidgetClosing).
            MainWindow = _widgetWindow;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            SessionEnding += (s, a) => _exiting = true;

            _tray = new TrayIcon(_widgetWindow, () => _widgetWindow.IsVisible);
            _tray.Clicked += (s, a) => ToggleWidget();
            _tray.SettingsRequested += (s, a) => ShowSettings();
            _tray.ExpandedRequested += (s, a) => ShowExpanded();
            _tray.ExitRequested += (s, a) => ExitApplication();
            UpdateTrayToolTip();

            // Keeps running while the widget is hidden: the tray tooltip shows the same counts.
            _scheduler = new RefreshScheduler(Dispatcher, _clock, () =>
            {
                widget.Refresh();
                _expanded?.Refresh();
                UpdateTrayToolTip();
                if (_settingsWindow != null)
                {
                    _settingsViewModel?.RefreshExternalState();
                }

                MemoryTrimmer.TrimWhenIdle(Dispatcher);
            });

            _widgetWindow.Show();
        }

        /// <summary>Opens the expanded view, or brings the existing one forward.</summary>
        private void ShowExpanded()
        {
            if (_expandedWindow != null)
            {
                if (_expandedWindow.WindowState == WindowState.Minimized)
                {
                    _expandedWindow.WindowState = WindowState.Normal;
                }

                _expandedWindow.Activate();
                return;
            }

            // The view model lives only as long as the window, so nothing is refreshed for a closed view.
            var viewModel = new ExpandedViewModel(_clock!, _zoneClock!, _settings!);
            var window = new ExpandedWindow(viewModel, _theme!);
            RestoreExpandedBounds(window, _settings!.Current);
            window.SettingsRequested += (s, a) => ShowSettings();
            window.AddCountryRequested += (s, a) =>
                new AddCountryWindow(new AddCountryViewModel(_settings, _clock!, _zoneClock!)) { Owner = window }.ShowDialog();
            window.Closing += (s, a) => SaveExpandedBounds(window);
            window.Closed += (s, a) =>
            {
                viewModel.Detach();
                _expanded = null;
                _expandedWindow = null;
            };

            _expanded = viewModel;
            _expandedWindow = window;
            window.Show();
        }

        /// <summary>Uses the remembered size, and the remembered position only if it is still on a screen.</summary>
        private static void RestoreExpandedBounds(Window window, AppSettings settings)
        {
            if (!(settings.ExpandedLeft is double left) || !(settings.ExpandedTop is double top) ||
                !(settings.ExpandedWidth is double width) || !(settings.ExpandedHeight is double height))
            {
                return;
            }

            window.Width = Math.Max(window.MinWidth, width);
            window.Height = Math.Max(window.MinHeight, height);
            var screen = new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight);
            var visible = Rect.Intersect(new Rect(left, top, window.Width, window.Height), screen);
            if (!visible.IsEmpty && visible.Width >= 100 && visible.Height >= 60)
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = left;
                window.Top = top;
            }
        }

        private void SaveExpandedBounds(Window window)
        {
            // A maximized or minimized window reports its screen-filling or off-screen bounds;
            // RestoreBounds is where it sits as a normal window.
            var bounds = window.WindowState == WindowState.Normal
                ? new Rect(window.Left, window.Top, window.Width, window.Height)
                : window.RestoreBounds;
            if (bounds.IsEmpty || double.IsNaN(bounds.Left) || double.IsNaN(bounds.Top))
            {
                return;
            }

            _settings!.Update(s =>
            {
                s.ExpandedLeft = bounds.Left;
                s.ExpandedTop = bounds.Top;
                s.ExpandedWidth = bounds.Width;
                s.ExpandedHeight = bounds.Height;
            }, notify: false);
        }

        /// <summary>Ends the application. Closing the widget alone only hides it to the tray.</summary>
        private void ExitApplication()
        {
            _exiting = true;
            _widgetWindow?.Close();
        }

        private void OnWidgetClosing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            SavePosition();
            if (!_exiting)
            {
                e.Cancel = true;
                HideWidget();
            }
        }

        private void HideWidget()
        {
            SavePosition();
            _widgetWindow?.Hide();
            MemoryTrimmer.TrimWhenIdle(Dispatcher);
        }

        /// <summary>Tray click: hide the widget if it is showing, otherwise bring it back in front.</summary>
        private void ToggleWidget()
        {
            var window = _widgetWindow;
            if (window == null)
            {
                return;
            }

            if (window.IsVisible)
            {
                HideWidget();
            }
            else
            {
                _widget?.Refresh();
                window.Show();
                window.Activate();
            }
        }

        /// <summary>Sizes the widget for the chosen layout, leaving its top-left corner where it is.</summary>
        private void ApplyLayout()
        {
            var window = _widgetWindow;
            if (window == null || _widget == null)
            {
                return;
            }

            // Only when the layout actually changes: other settings changes must not undo a resize.
            var compact = _widget.IsCompact;
            if (_appliedCompact == compact)
            {
                return;
            }

            _appliedCompact = compact;
            var settings = _settings!.Current;
            window.Width = (compact ? settings.CompactWidth : settings.StandardWidth) ?? (compact ? 340 : 380);
            window.Height = (compact ? settings.CompactHeight : settings.StandardHeight) ?? (compact ? 600 : 640);
        }

        /// <summary>Remembers the widget's size for the layout it is in.</summary>
        private void SaveWidgetSize()
        {
            var window = _widgetWindow;
            if (window == null || _widget == null || double.IsNaN(window.Width) || double.IsNaN(window.Height))
            {
                return;
            }

            var compact = _widget.IsCompact;
            var current = _settings!.Current;
            var width = (compact ? current.CompactWidth : current.StandardWidth) ?? (compact ? 340 : 380);
            var height = (compact ? current.CompactHeight : current.StandardHeight) ?? (compact ? 600 : 640);
            if (width == window.Width && height == window.Height)
            {
                return;
            }

            _settings.Update(s =>
            {
                if (compact)
                {
                    s.CompactWidth = window.Width;
                    s.CompactHeight = window.Height;
                }
                else
                {
                    s.StandardWidth = window.Width;
                    s.StandardHeight = window.Height;
                }
            }, notify: false);
        }

        private void UpdateTrayToolTip()
        {
            if (_widget != null)
            {
                _tray?.SetToolTip("World Business Hours\n" + _widget.Summary);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _tray?.Dispose();
            _scheduler?.Dispose();
            _theme?.Dispose();
            _clock?.Dispose();
            base.OnExit(e);
        }

        /// <summary>Opens Settings, or brings the existing Settings window forward.</summary>
        private void ShowSettings()
        {
            if (_settingsWindow != null)
            {
                if (_settingsWindow.WindowState == WindowState.Minimized)
                {
                    _settingsWindow.WindowState = WindowState.Normal;
                }

                _settingsWindow.Activate();
                return;
            }

            // The view model outlives the window, so Settings reopens on the page it was left on.
            _settingsViewModel = _settingsViewModel ?? new SettingsViewModel(_settings!, _clock!, _zoneClock!, _startup!);
            _settingsWindow = new SettingsWindow(_settingsViewModel, _theme!);
            _settingsWindow.Closed += (s, a) => _settingsWindow = null;
            _settingsWindow.Show();
        }

        /// <summary>Uses the saved position only if the widget would still be visible there.</summary>
        private static void RestorePosition(Window window, AppSettings settings)
        {
            if (!(settings.WindowLeft is double left) || !(settings.WindowTop is double top))
            {
                return;
            }

            var screen = new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight);
            var visible = Rect.Intersect(new Rect(left, top, window.Width, window.Height), screen);
            if (!visible.IsEmpty && visible.Width >= 100 && visible.Height >= 60)
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = left;
                window.Top = top;
            }
        }

        private void SavePosition()
        {
            var window = _widgetWindow;
            var current = _settings!.Current;
            if (window == null || double.IsNaN(window.Left) || double.IsNaN(window.Top) ||
                (current.WindowLeft == window.Left && current.WindowTop == window.Top))
            {
                return;
            }

            _settings.Update(s =>
            {
                s.WindowLeft = window.Left;
                s.WindowTop = window.Top;
            }, notify: false);
        }
    }
}
