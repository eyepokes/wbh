using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace Wbh.Core.ViewModels
{
    /// <summary>One day of the week in a country's own business days.</summary>
    public sealed class CountryDayViewModel
    {
        private readonly Action<bool> _set;
        private bool _isOn;

        public CountryDayViewModel(DayOfWeek day, bool isOn, Action<bool> set)
        {
            Day = day;
            _isOn = isOn;
            _set = set;
        }

        public DayOfWeek Day { get; }

        public string Short => Day.ToString().Substring(0, 3);

        public string Full => Day.ToString();

        public bool IsOn
        {
            get => _isOn;
            set
            {
                if (_isOn != value)
                {
                    _isOn = value;
                    _set(value);
                }
            }
        }
    }

    /// <summary>
    /// The "own business hours" controls of one country on the Countries &amp; time zones page.
    /// While switched off it shows the general hours the country currently follows.
    /// </summary>
    public sealed class CountryHoursViewModel
    {
        private const int StepMinutes = 30;
        private readonly Action<bool> _setCustom;
        private bool _isCustom;

        public CountryHoursViewModel(bool isCustom, string startText, string endText, IReadOnlyList<CountryDayViewModel> days, Action<bool> setCustom, Action<int> stepStart, Action<int> stepEnd)
        {
            _isCustom = isCustom;
            _setCustom = setCustom;
            StartText = startText;
            EndText = endText;
            Days = days;
            StartEarlierCommand = new RelayCommand(() => stepStart(-StepMinutes));
            StartLaterCommand = new RelayCommand(() => stepStart(StepMinutes));
            EndEarlierCommand = new RelayCommand(() => stepEnd(-StepMinutes));
            EndLaterCommand = new RelayCommand(() => stepEnd(StepMinutes));
        }

        /// <summary>True when the country has its own hours instead of the general ones.</summary>
        public bool IsCustom
        {
            get => _isCustom;
            set
            {
                if (_isCustom != value)
                {
                    _isCustom = value;
                    _setCustom(value);
                }
            }
        }

        public string StartText { get; }

        public string EndText { get; }

        public IReadOnlyList<CountryDayViewModel> Days { get; }

        public ICommand StartEarlierCommand { get; }

        public ICommand StartLaterCommand { get; }

        public ICommand EndEarlierCommand { get; }

        public ICommand EndLaterCommand { get; }
    }
}
