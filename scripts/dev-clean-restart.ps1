param(
    [string]$Configuration = "Debug",
    [string]$FrameworkClient = "net10.0-android",
    [string]$AdbTarget = "emulator-5554",
    [string]$AvdName = "pixel_5_-_api_34"
)

$ErrorActionPreference = "Stop"

function Step($text) {
    Write-Host ""
    Write-Host "==> $text" -ForegroundColor Yellow
}

$repo = Split-Path -Parent $PSScriptRoot
$hostProj = Join-Path $repo "src/HomeDeck.Host/HomeDeck.Host.csproj"
$clientProj = Join-Path $repo "src/HomeDeck.Client/HomeDeck.Client.csproj"
$testsProj = Join-Path $repo "tests/HomeDeck.Core.Tests/HomeDeck.Core.Tests.csproj"

Step "Killing stale host and freeing port 8910"
Get-Process -Name HomeDeck.Host -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$listeners = Get-NetTCPConnection -LocalPort 8910 -State Listen -ErrorAction SilentlyContinue
foreach ($l in $listeners) {
    Stop-Process -Id $l.OwningProcess -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Seconds 1

Step "Ensuring Android emulator is up"
$adbOnline = $false
try {
    adb -s $AdbTarget get-state | Out-Null
    $adbOnline = $true
} catch {
    $adbOnline = $false
}
if (-not $adbOnline) {
    Start-Process -FilePath "emulator" -ArgumentList @("-avd",$AvdName,"-no-snapshot-save","-no-boot-anim")
}
$deviceOnline = $false
for ($i = 0; $i -lt 60; $i++) {
    try {
        $state = (adb -s $AdbTarget get-state 2>$null).Trim()
        if ($state -eq "device") { $deviceOnline = $true; break }
    } catch {}
    Start-Sleep -Seconds 1
}
if (-not $deviceOnline) { throw "ADB target not online: $AdbTarget" }

$booted = $false
for ($i = 0; $i -lt 80; $i++) {
    $v = (adb -s $AdbTarget shell getprop sys.boot_completed 2>$null).Trim()
    if ($v -eq "1") { $booted = $true; break }
    Start-Sleep -Seconds 2
}
if (-not $booted) { throw "Android boot did not complete on $AdbTarget" }

Step "Running tests"
dotnet test "$testsProj" -c $Configuration -nologo -v:m

Step "Building host and starting host"
dotnet build "$hostProj" -c $Configuration -nologo -v:m
Start-Process -FilePath "dotnet" -ArgumentList @("run","--project",$hostProj,"--no-build","-c",$Configuration)
Start-Sleep -Seconds 2

Step "Building and launching Android client"
dotnet build "$clientProj" -c $Configuration -f $FrameworkClient -nologo -v:m
adb -s $AdbTarget shell monkey -p com.homedeck.client -c android.intent.category.LAUNCHER 1 | Out-Null

Write-Host ""
Write-Host "Clean restart complete." -ForegroundColor Green
