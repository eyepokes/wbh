using System;
using System.Windows;
using Microsoft.Win32;
using Wbh.Core;

namespace Wbh.App
{
    /// <summary>
    /// Loads the light or dark palette according to the theme preference. With "System" it
    /// follows the Windows app mode, including when that is changed while the widget runs.
    /// </summary>
    internal sealed class ThemeService : IDisposable
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        private readonly Application _app;
        private readonly SettingsService _settings;
        private bool? _isLight;

        public ThemeService(Application app, SettingsService settings)
        {
            _app = app;
            _settings = settings;
            _settings.Changed += OnSettingsChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        /// <summary>True while the light palette is loaded.</summary>
        public bool IsLight => _isLight == true;

        /// <summary>Raised after the palette was switched.</summary>
        public event EventHandler? Applied;

        /// <summary>True when Windows apps are set to light mode. Dark is assumed if the setting is absent.</summary>
        public static bool WindowsUsesLightTheme()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey))
            {
                return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
            }
        }

        /// <summary>Loads the palette the preference asks for, if it is not already loaded.</summary>
        public void Apply()
        {
            var theme = _settings.Current.Theme;
            var light = theme == AppSettings.ThemeLight || (theme != AppSettings.ThemeDark && WindowsUsesLightTheme());
            if (_isLight == light)
            {
                return;
            }

            _isLight = light;
            var palette = new ResourceDictionary
            {
                Source = new Uri(light ? "Themes/Light.xaml" : "Themes/Dark.xaml", UriKind.Relative),
            };

            // Slot 0 is the palette; the shared control styles follow it and stay loaded.
            _app.Resources.MergedDictionaries[0] = palette;
            Applied?.Invoke(this, EventArgs.Empty);
        }

        private void OnSettingsChanged(object? sender, EventArgs e) => Apply();

        private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
        {
            // Raised for many unrelated settings; Apply() does nothing unless the palette changes.
            _app.Dispatcher.BeginInvoke(new Action(Apply));
        }

        public void Dispose()
        {
            _settings.Changed -= OnSettingsChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }
    }
}
