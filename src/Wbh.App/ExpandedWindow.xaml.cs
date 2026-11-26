using System;
using System.Windows;
using Wbh.Core.ViewModels;

namespace Wbh.App
{
    /// <summary>The expanded view: every shown zone in detail, in an ordinary resizable window.</summary>
    public partial class ExpandedWindow : Window
    {
        private readonly ThemeService _theme;

        internal ExpandedWindow(ExpandedViewModel viewModel, ThemeService theme)
        {
            _theme = theme;
            InitializeComponent();
            DataContext = viewModel;
            _theme.Applied += OnThemeApplied;
        }

        /// <summary>The user asked for Settings.</summary>
        public event EventHandler? SettingsRequested;

        /// <summary>The user asked for the Add country dialog.</summary>
        public event EventHandler? AddCountryRequested;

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

        private void OnSettingsClick(object sender, RoutedEventArgs e)
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnAddCountryClick(object sender, RoutedEventArgs e)
        {
            AddCountryRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
