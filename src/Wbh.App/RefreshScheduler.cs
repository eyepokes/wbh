using System;
using System.Windows.Threading;
using Microsoft.Win32;
using Wbh.Core;

namespace Wbh.App
{
    /// <summary>
    /// Decides when the widget recomputes what it shows: at every minute boundary, right after
    /// the computer wakes up, and when the system clock or time zone is changed. Between those
    /// moments the process does nothing.
    /// </summary>
    internal sealed class RefreshScheduler : IDisposable
    {
        // Fire just after the boundary so the new minute is certain to have started.
        private static readonly TimeSpan Margin = TimeSpan.FromMilliseconds(50);

        private readonly Dispatcher _dispatcher;
        private readonly IClock _clock;
        private readonly Action _refresh;
        private readonly DispatcherTimer _timer;

        public RefreshScheduler(Dispatcher dispatcher, IClock clock, Action refresh)
        {
            _dispatcher = dispatcher;
            _clock = clock;
            _refresh = refresh;
            _timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher);
            _timer.Tick += (s, e) => RefreshNow();

            _clock.Changed += OnExternalChange;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            ScheduleNextMinute();
        }

        private void RefreshNow()
        {
            _refresh();
            ScheduleNextMinute();
        }

        /// <summary>Re-aims the timer at the next minute boundary, so it never drifts.</summary>
        private void ScheduleNextMinute()
        {
            var now = _clock.UtcNow;
            var sinceMinute = TimeSpan.FromTicks(now.Ticks % TimeSpan.TicksPerMinute);
            _timer.Stop();
            _timer.Interval = TimeSpan.FromMinutes(1) - sinceMinute + Margin;
            _timer.Start();
        }

        private void OnExternalChange(object? sender, EventArgs e)
        {
            // System events arrive on their own thread.
            _dispatcher.BeginInvoke(new Action(RefreshNow));
        }

        private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                _dispatcher.BeginInvoke(new Action(RefreshNow));
            }
        }

        public void Dispose()
        {
            _timer.Stop();
            _clock.Changed -= OnExternalChange;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        }
    }
}
