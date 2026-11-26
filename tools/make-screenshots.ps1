# Retakes the screenshots in docs\screenshots from the release build.
#
#   build.cmd
#   powershell -ExecutionPolicy Bypass -File tools\make-screenshots.ps1
#
# The application is started with --settings pointing at a temporary file, so the pictures show
# the default countries and your own settings are neither read nor changed. Windows are driven
# through UI Automation and captured directly, so nothing else on the screen gets into the
# pictures and no mouse or keyboard input is sent. Close a running wbh.exe first.

param(
    [string]$Exe = (Join-Path $PSScriptRoot "..\src\Wbh.App\bin\Release\net48\wbh.exe"),
    [string]$Out = (Join-Path $PSScriptRoot "..\docs\screenshots")
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Shot {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NID { public int cbSize; public IntPtr hWnd; public int uID; public int uFlags; public int uCallbackMessage; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip; public int dwState; public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo; public int uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle; public int dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int msg, ref NID data);
    // Removes the tray icon of a window we are about to stop, so no dead icon is left behind.
    public static void RemoveTrayIcon(IntPtr hwnd) { var d = new NID(); d.cbSize = Marshal.SizeOf(typeof(NID)); d.hWnd = hwnd; d.uID = 1; Shell_NotifyIcon(2, ref d); }
}
"@
[Shot]::SetProcessDPIAware() | Out-Null

$AE = [System.Windows.Automation.AutomationElement]
$CT = [System.Windows.Automation.ControlType]

function Windows-Of([int]$id) {
    @($AE::RootElement.FindAll('Children', (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $id))))
}

function Has-Edit($window) {
    [bool]$window.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::Edit)))
}

function Find($root, [string]$name, $type) {
    $byName = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name)
    $byType = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $type)
    $element = $root.FindFirst('Descendants', (New-Object System.Windows.Automation.AndCondition($byName, $byType)))
    if (-not $element) { throw "No '$name' found." }
    $element
}

function Press($root, [string]$name, $type = $CT::Button) {
    (Find $root $name $type).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 500
}

function Choose($root, [string]$name, $type) {
    (Find $root $name $type).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 500
}

function Switch-It($root, [string]$name) {
    (Find $root $name $CT::CheckBox).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    Start-Sleep -Milliseconds 500
}

function Capture($window, [string]$file) {
    $handle = [IntPtr]$window.Current.NativeWindowHandle
    $r = New-Object Shot+RECT
    [Shot]::GetWindowRect($handle, [ref]$r) | Out-Null
    $bitmap = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $dc = $graphics.GetHdc()
    [Shot]::PrintWindow($handle, $dc, 2) | Out-Null   # 2: the window paints itself in full
    $graphics.ReleaseHdc($dc); $graphics.Dispose()
    $path = Join-Path $Out $file
    $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bitmap.Dispose()
    "  $file"
}

if (Get-Process wbh -ErrorAction SilentlyContinue) { throw "wbh.exe is running. Exit it first (tray icon, Exit)." }
if (-not (Test-Path $Exe)) { throw "Build first: $Exe not found." }
New-Item -ItemType Directory -Force $Out | Out-Null

$settings = Join-Path ([System.IO.Path]::GetTempPath()) ("wbh-screenshots-" + [Guid]::NewGuid().ToString("N") + ".json")
$process = Start-Process $Exe -ArgumentList "--settings", "`"$settings`"" -PassThru
Start-Sleep -Seconds 4
try {
    $title = "World Business Hours"
    $widget = Windows-Of $process.Id | Where-Object { $_.Current.Name -eq $title } | Select-Object -First 1
    $widgetHandle = [IntPtr]$widget.Current.NativeWindowHandle

    Press $widget "Settings"
    Start-Sleep -Seconds 1
    $settingsWindow = Windows-Of $process.Id | Where-Object { $_.Current.Name -eq "Settings" } | Select-Object -First 1

    "Saving to $Out"
    Choose $settingsWindow "General" $CT::ListItem
    Choose $settingsWindow "Dark" $CT::RadioButton
    Capture $widget "widget-compact-dark.png"
    Choose $settingsWindow "Light" $CT::RadioButton
    Capture $widget "widget-compact-light.png"
    Choose $settingsWindow "Dark" $CT::RadioButton

    # Standard layout with one zone selected.
    Switch-It $settingsWindow "Compact mode"
    Press $widget "Pacific"
    Capture $widget "widget-standard.png"
    Capture $settingsWindow "settings-general.png"

    Choose $settingsWindow "Business hours" $CT::ListItem
    Capture $settingsWindow "settings-business-hours.png"

    Choose $settingsWindow "Countries & time zones" $CT::ListItem
    Press $settingsWindow "Time zones for United States"
    Capture $settingsWindow "settings-countries.png"

    Press $settingsWindow "Add country"
    Start-Sleep -Seconds 1
    $dialog = Windows-Of $process.Id | Where-Object { $_.Current.Name -eq "Add country" } | Select-Object -First 1
    if (-not $dialog) { $dialog = Find $settingsWindow "Add country" $CT::Window }
    Press $dialog "Brazil"
    Capture $dialog "add-country.png"
    Press $dialog "Cancel"

    Press $widget "Expanded view"
    Start-Sleep -Seconds 1
    $expanded = Windows-Of $process.Id | Where-Object { $_.Current.Name -eq $title -and (Has-Edit $_) } | Select-Object -First 1
    Press $expanded "Pacific"
    Capture $expanded "expanded-view.png"
}
finally {
    if ($widgetHandle) { [Shot]::RemoveTrayIcon($widgetHandle) }
    Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    Remove-Item $settings -ErrorAction SilentlyContinue
}
