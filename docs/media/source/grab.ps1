# Captures one window as a numbered JPEG sequence with PrintWindow (works for WinUI windows, no screen capture, no cursor).
param([int]$ProcessId, [string]$Dir, [int]$Seconds, [int]$Fps = 8)
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Grab {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
'@
[Grab]::SetProcessDPIAware() | Out-Null
New-Item -ItemType Directory -Force $Dir | Out-Null
$h = (Get-Process -Id $ProcessId).MainWindowHandle
$codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$q = New-Object System.Drawing.Imaging.EncoderParameters(1)
$q.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality, [long]92)
$sw = [Diagnostics.Stopwatch]::StartNew(); $n = 0; $step = 1000.0 / $Fps
while ($sw.Elapsed.TotalSeconds -lt $Seconds) {
    $t0 = $sw.ElapsedMilliseconds
    $r = New-Object Grab+RECT; [Grab]::GetWindowRect($h, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($r.R - $r.L), ($r.B - $r.T))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    [Grab]::PrintWindow($h, $dc, 2) | Out-Null
    $g.ReleaseHdc($dc); $g.Dispose()
    $n++; $bmp.Save((Join-Path $Dir ('{0:00000}.jpg' -f $n)), $codec, $q); $bmp.Dispose()
    $left = $step - ($sw.ElapsedMilliseconds - $t0); if ($left -gt 0) { Start-Sleep -Milliseconds ([int]$left) }
}
@{ frames = $n; seconds = $sw.Elapsed.TotalSeconds } | ConvertTo-Json | Set-Content (Join-Path $Dir 'info.json')
