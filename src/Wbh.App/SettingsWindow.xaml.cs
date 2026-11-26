using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using Wbh.Core.ViewModels;

namespace Wbh.App
{
    public partial class SettingsWindow : Window
    {
        private readonly SettingsViewModel _viewModel;
        private readonly ThemeService _theme;

        internal SettingsWindow(SettingsViewModel viewModel, ThemeService theme)
        {
            _viewModel = viewModel;
            _theme = theme;
            InitializeComponent();
            DataContext = viewModel;

            var version = Assembly.GetExecutingAssembly().GetName().Version;
            VersionText.Text = "Version " + version.Major + "." + version.Minor;

            _theme.Applied += OnThemeApplied;

            // Values such as the start-with-Windows registration can change behind our back.
            Activated += (s, e) => _viewModel.RefreshExternalState();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WindowEffects.UseDarkTitleBar(this, !_theme.IsLight);
        }

        protected override void OnClosed(EventArgs e)
        {
            _theme.Applied -= OnThemeApplied;
            base.OnClosed(e);
        }

        private void OnThemeApplied(object? sender, EventArgs e)
        {
            WindowEffects.UseDarkTitleBar(this, !_theme.IsLight);
        }

        private void OnAddCountryClick(object sender, RoutedEventArgs e)
        {
            new AddCountryWindow(_viewModel.CreateAddCountry()) { Owner = this }.ShowDialog();
        }

        private void OnWindowsTimeSettingsClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:dateandtime") { UseShellExecute = true });
            }
            catch (Win32Exception)
            {
                // No handler for the settings link on this system; nothing useful to do.
            }
        }
    }
}
