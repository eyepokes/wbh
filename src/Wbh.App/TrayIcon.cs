using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Wbh.App
{
    /// <summary>
    /// The application's icon in the Windows notification area, done directly through the shell
    /// API so that Windows Forms does not have to be loaded just for a tray icon.
    ///
    /// Callback messages from the icon arrive at the owner window's handle, which exists even
    /// while that window is hidden.
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        /// <summary>The message the shell sends to the owner window for mouse activity on the icon.</summary>
        public const int CallbackMessage = 0x8000 + 1;   // WM_APP + 1

        private const int IconId = 1;
        private const int NimAdd = 0, NimModify = 1, NimDelete = 2;
        private const int NifMessage = 1, NifIcon = 2, NifTip = 4;
        private const int WmNull = 0x0000, WmLButtonUp = 0x0202, WmRButtonUp = 0x0205;
        private const int ImageIcon = 1, SmCxSmIcon = 49, SmCySmIcon = 50;
        private const int MfString = 0x0000, MfSeparator = 0x0800;
        private const int TpmRightButton = 0x0002, TpmBottomAlign = 0x0020, TpmReturnCmd = 0x0100;
        private const int CommandToggle = 1, CommandSettings = 2, CommandExit = 3, CommandExpanded = 4;

        // The icon group that the C# compiler embeds for ApplicationIcon.
        private static readonly IntPtr ApplicationIconResource = new IntPtr(32512);

        private readonly IntPtr _window;
        private readonly HwndSource _source;
        private readonly int _taskbarCreated;
        private readonly IntPtr _icon;
        private readonly Func<bool> _isWidgetVisible;
        private string _toolTip = "World Business Hours";
        private bool _added;

        /// <param name="owner">The window that receives the icon's messages.</param>
        /// <param name="isWidgetVisible">Tells the menu whether to offer "Show widget" or "Hide widget".</param>
        public TrayIcon(Window owner, Func<bool> isWidgetVisible)
        {
            _isWidgetVisible = isWidgetVisible;
            _window = new WindowInteropHelper(owner).EnsureHandle();
            _source = HwndSource.FromHwnd(_window);
            _source.AddHook(WindowProc);

            // Explorer broadcasts this when the taskbar is (re)created; icons have to be added again.
            _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
            _icon = LoadImage(GetModuleHandle(null), ApplicationIconResource, ImageIcon, GetSystemMetrics(SmCxSmIcon), GetSystemMetrics(SmCySmIcon), 0);
            Add();
        }

        /// <summary>The icon was clicked.</summary>
        public event EventHandler? Clicked;

        /// <summary>"Expanded view" was chosen from the menu.</summary>
        public event EventHandler? ExpandedRequested;

        /// <summary>"Settings" was chosen from the menu.</summary>
        public event EventHandler? SettingsRequested;

        /// <summary>"Exit" was chosen from the menu.</summary>
        public event EventHandler? ExitRequested;

        /// <summary>Sets the text shown when the pointer rests on the icon (at most 127 characters).</summary>
        public void SetToolTip(string text)
        {
            if (text.Length > 127)
            {
                text = text.Substring(0, 127);
            }

            if (text == _toolTip)
            {
                return;
            }

            _toolTip = text;
            if (_added)
            {
                var data = CreateData(NifTip);
                Shell_NotifyIcon(NimModify, ref data);
            }
        }

        public void Dispose()
        {
            _source.RemoveHook(WindowProc);
            if (_added)
            {
                var data = CreateData(0);
                Shell_NotifyIcon(NimDelete, ref data);
                _added = false;
            }

            if (_icon != IntPtr.Zero)
            {
                DestroyIcon(_icon);
            }
        }

        private void Add()
        {
            var data = CreateData(NifMessage | NifIcon | NifTip);
            _added = Shell_NotifyIcon(NimAdd, ref data);
        }

        private NotifyIconData CreateData(int flags)
        {
            return new NotifyIconData
            {
                Size = Marshal.SizeOf(typeof(NotifyIconData)),
                Window = _window,
                Id = IconId,
                Flags = flags,
                CallbackMessage = CallbackMessage,
                Icon = _icon,
                Tip = _toolTip,
                Info = string.Empty,
                InfoTitle = string.Empty,
            };
        }

        private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == CallbackMessage)
            {
                switch (lParam.ToInt64() & 0xFFFF)
                {
                    case WmLButtonUp:
                        Clicked?.Invoke(this, EventArgs.Empty);
                        break;
                    case WmRButtonUp:
                        ShowMenu();
                        break;
                }

                handled = true;
            }
            else if (message == _taskbarCreated)
            {
                Add();
            }

            return IntPtr.Zero;
        }

        private void ShowMenu()
        {
            var menu = CreatePopupMenu();
            try
            {
                AppendMenu(menu, MfString, new IntPtr(CommandToggle), _isWidgetVisible() ? "Hide widget" : "Show widget");
                AppendMenu(menu, MfString, new IntPtr(CommandExpanded), "Expanded view");
                AppendMenu(menu, MfString, new IntPtr(CommandSettings), "Settings");
                AppendMenu(menu, MfSeparator, IntPtr.Zero, null);
                AppendMenu(menu, MfString, new IntPtr(CommandExit), "Exit");

                // Without becoming foreground first, the menu would not close when the user clicks elsewhere.
                GetCursorPos(out var cursor);
                SetForegroundWindow(_window);
                var command = TrackPopupMenuEx(menu, TpmRightButton | TpmBottomAlign | TpmReturnCmd, cursor.X, cursor.Y, _window, IntPtr.Zero);
                PostMessage(_window, WmNull, IntPtr.Zero, IntPtr.Zero);

                switch (command)
                {
                    case CommandToggle: Clicked?.Invoke(this, EventArgs.Empty); break;
                    case CommandExpanded: ExpandedRequested?.Invoke(this, EventArgs.Empty); break;
                    case CommandSettings: SettingsRequested?.Invoke(this, EventArgs.Empty); break;
                    case CommandExit: ExitRequested?.Invoke(this, EventArgs.Empty); break;
                }
            }
            finally
            {
                DestroyMenu(menu);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NotifyIconData
        {
            public int Size;
            public IntPtr Window;
            public int Id;
            public int Flags;
            public int CallbackMessage;
            public IntPtr Icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Tip;
            public int State;
            public int StateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string Info;
            public int Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string InfoTitle;
            public int InfoFlags;
            public Guid GuidItem;
            public IntPtr BalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X;
            public int Y;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Shell_NotifyIcon(int message, ref NotifyIconData data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string name);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadImage(IntPtr instance, IntPtr name, int type, int width, int height, int flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenu(IntPtr menu, int flags, IntPtr id, string? text);

        [DllImport("user32.dll")]
        private static extern int TrackPopupMenuEx(IntPtr menu, int flags, int x, int y, IntPtr window, IntPtr parameters);

        [DllImport("user32.dll")]
        private static extern bool DestroyMenu(IntPtr menu);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out Point point);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string? name);
    }
}
