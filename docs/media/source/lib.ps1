# Helpers for recording HomeDeck scenes: app windows through ffmpeg, the phone through adb screenrecord.
# Safety: only navigation tiles are pressed, the host always runs on a scratch data folder, the mouse is never moved.
$script:Root   = Split-Path -Parent $PSScriptRoot
$script:Adb    = 'C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe'
$script:Marks  = New-Object System.Collections.ArrayList
$script:T0     = $null

Add-Type -Name Win -Namespace Rec -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetWindowPos(System.IntPtr h, System.IntPtr a, int x, int y, int cx, int cy, uint f);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool ShowWindow(System.IntPtr h, int c);
[System.Runtime.InteropServices.DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(System.IntPtr h, int a, out RECT r, int s);
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
'@

function Wait-Window([int]$ProcessId, [int]$Seconds = 40) {
    for ($i = 0; $i -lt $Seconds * 2; $i++) {
        $h = (Get-Process -Id $ProcessId -ErrorAction Stop).MainWindowHandle
        if ($h -ne [IntPtr]::Zero) { return $h }
        Start-Sleep -Milliseconds 500
    }
    throw "no window for process $ProcessId"
}

function Place-Window($h, [int]$x, [int]$y, [int]$w, [int]$hgt) {
    [Rec.Win]::ShowWindow($h, 4) | Out-Null
    [Rec.Win]::SetWindowPos($h, [IntPtr]::Zero, $x, $y, $w, $hgt, 0x0014) | Out-Null
    Start-Sleep -Milliseconds 800
}

# Visible frame of the window in screen pixels (the area the capture returns).
function Get-Frame($h) {
    $r = New-Object Rec.Win+RECT
    [Rec.Win]::DwmGetWindowAttribute($h, 9, [ref]$r, 16) | Out-Null
    [pscustomobject]@{ x = $r.L; y = $r.T; w = $r.R - $r.L; h = $r.B - $r.T }
}

function Start-PcRec($h, [string]$dir, [int]$seconds) {
    $procId = (Get-Process | Where-Object { $_.MainWindowHandle -eq $h } | Select-Object -First 1).Id
    Start-Process pwsh -ArgumentList @('-NoProfile','-File',"$PSScriptRoot\grab.ps1",'-ProcessId',"$procId",'-Dir',$dir,'-Seconds',"$seconds") -PassThru -WindowStyle Hidden
}
# Turns the captured frames into an mp4 whose duration matches the real capture time.
function Save-PcRec([string]$dir, [string]$out) {
    $i = Get-Content (Join-Path $dir 'info.json') | ConvertFrom-Json
    $fps = [math]::Round($i.frames / $i.seconds, 3)
    ffmpeg -y -hide_banner -loglevel error -framerate $fps -i (Join-Path $dir '%05d.jpg') -vf fps=30 -c:v libx264 -preset medium -crf 16 -pix_fmt yuv420p $out
}

function Start-PhoneRec([int]$seconds) {
    & $script:Adb -s emulator-5554 shell rm -f /sdcard/rec.mp4 | Out-Null
    Start-Process $script:Adb -ArgumentList @('-s','emulator-5554','shell','screenrecord','--size','540x1170','--bit-rate','8000000','--time-limit',"$seconds",'/sdcard/rec.mp4') -PassThru -WindowStyle Hidden
}

function Pull-PhoneRec([string]$out) {
    Start-Sleep -Seconds 2
    & $script:Adb -s emulator-5554 pull /sdcard/rec.mp4 $out | Out-Null
}

function Start-Marks { $script:T0 = Get-Date; $script:Marks.Clear() | Out-Null }
# Seconds since the recorders were started; the recorders need about half a second to deliver their first frame.
function Mark([string]$text) {
    $t = [math]::Round(((Get-Date) - $script:T0).TotalSeconds + 0.5, 2)
    $script:Marks.Add([pscustomobject]@{ t = $t; text = $text }) | Out-Null
}
function Save-Marks([string]$path) { $script:Marks | ConvertTo-Json -AsArray | Set-Content $path -Encoding utf8 }

function Phone-Tap([int]$x, [int]$y) { & $script:Adb -s emulator-5554 shell input tap $x $y | Out-Null }
function Phone-Key([int]$k) { & $script:Adb -s emulator-5554 shell input keyevent $k | Out-Null }
function Phone-Digits([string]$digits) {
    foreach ($d in $digits.ToCharArray()) { & $script:Adb -s emulator-5554 shell input text "$d" | Out-Null; Start-Sleep -Milliseconds 220 }
}
# Clean status bar: fixed clock, full signal, no notifications.
function Phone-Demo {
    $a = @('-s','emulator-5554','shell')
    & $script:Adb @a settings put global sysui_demo_allowed 1
    foreach ($c in @('enter','clock -e hhmm 1000','battery -e level 100 -e plugged false','network -e wifi show -e level 4','network -e mobile show -e datatype none -e level 4','notifications -e visible false')) {
        & $script:Adb @a am broadcast -a com.android.systemui.demo -e command @($c -split ' ') | Out-Null
    }
}
function Phone-DemoOff { & $script:Adb -s emulator-5554 shell am broadcast -a com.android.systemui.demo -e command exit | Out-Null }

function Ui([string]$procId, [hashtable]$a) {
    $env:UIA_PID = $procId
    $old = $ErrorActionPreference; $ErrorActionPreference = 'SilentlyContinue'   # off-screen elements raise harmless errors
    try { & (Join-Path $script:Root 'ui.ps1') @a 2>$null } finally { $ErrorActionPreference = $old }
}
