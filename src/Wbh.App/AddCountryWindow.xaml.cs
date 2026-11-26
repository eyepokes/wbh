using System;
using System.Windows;
using System.Windows.Input;
using Wbh.Core.ViewModels;

namespace Wbh.App
{
    public partial class AddCountryWindow : Window
    {
        private readonly AddCountryViewModel _viewModel;

        internal AddCountryWindow(AddCountryViewModel viewModel)
        {
            _viewModel = viewModel;
            InitializeComponent();
            DataContext = viewModel;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WindowEffects.RoundCorners(this);
        }

        private void OnTitleMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void OnAddClick(object sender, RoutedEventArgs e)
        {
            if (_viewModel.Confirm())
            {
                DialogResult = true;
            }
        }
    }
}
