using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Wbh.App
{
    /// <summary>
    /// Hands idle memory back to Windows. WPF keeps tens of megabytes resident that an idle
    /// widget does not touch between refreshes; trimming the working set lets Windows reuse
    /// that physical memory. Pages the widget needs are brought back on the next repaint.
    /// </summary>
    internal static class MemoryTrimmer
    {
        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

        /// <summary>Trims once the dispatcher has nothing else to do.</summary>
        public static void TrimWhenIdle(Dispatcher dispatcher)
        {
            dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Trim));
        }

        private static void Trim()
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized);
            using (var process = Process.GetCurrentProcess())
            {
                SetProcessWorkingSetSize(process.Handle, new IntPtr(-1), new IntPtr(-1));
            }
        }
    }
}
