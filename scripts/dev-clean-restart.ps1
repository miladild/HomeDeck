param(
    [string]$Configuration = "Debug",
    [string]$FrameworkClient = "net10.0-android",
    [string]$AdbTarget = "emulator-5554",
    [string]$AvdName = ""
)

$ErrorActionPreference = "Stop"

function Step($text) {
    Write-Host ""
    Write-Host "==> $text" -ForegroundColor Yellow
}

$repo = Split-Path -Parent $PSScriptRoot
$hostProj = Join-Path $repo "src/HomeDeck.Host/HomeDeck.Host.csproj"
$clientProj = Join-Path $repo "src/HomeDeck.Client/HomeDeck.Client.csproj"
$testProjects = @(
    (Join-Path $repo "tests/HomeDeck.Core.Tests/HomeDeck.Core.Tests.csproj"),
    (Join-Path $repo "tests/HomeDeck.Networking.Tests/HomeDeck.Networking.Tests.csproj"))

Step "Killing stale host and freeing port 8910"
Get-Process -Name HomeDeck.Host -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$listeners = Get-NetTCPConnection -LocalPort 8910 -State Listen -ErrorAction SilentlyContinue
foreach ($l in $listeners) {
    Stop-Process -Id $l.OwningProcess -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Seconds 1

Step "Ensuring Android emulator is up"
# adb reports an absent device through its output and exit code, not by throwing.
$adbOnline = $false
try { $adbOnline = "$(adb -s $AdbTarget get-state 2>$null)".Trim() -eq "device" } catch {}
if (-not $adbOnline) {
    if (-not $AvdName) {
        $AvdName = emulator -list-avds | Where-Object { $_ -and $_ -notmatch '\s' } | Select-Object -First 1
        if (-not $AvdName) { throw "No Android virtual device found. Create one, or pass -AvdName." }
    }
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
    $v = "$(adb -s $AdbTarget shell getprop sys.boot_completed 2>$null)".Trim()
    if ($v -eq "1") { $booted = $true; break }
    Start-Sleep -Seconds 2
}
if (-not $booted) { throw "Android boot did not complete on $AdbTarget" }

Step "Running tests"
foreach ($testProject in $testProjects) {
    dotnet test "$testProject" -c $Configuration -nologo -v:m
    if ($LASTEXITCODE -ne 0) { throw "Tests failed: $testProject" }
}

Step "Building host and starting host"
dotnet build "$hostProj" -c $Configuration -nologo -v:m
if ($LASTEXITCODE -ne 0) { throw "Host build failed" }
Start-Process -FilePath "dotnet" -ArgumentList @("run","--project",$hostProj,"--no-build","-c",$Configuration)
Start-Sleep -Seconds 2

Step "Building, installing and launching Android client"
dotnet build "$clientProj" -c $Configuration -f $FrameworkClient -t:Install "-p:AdbTarget=-s $AdbTarget" -nologo -v:m
if ($LASTEXITCODE -ne 0) { throw "Client build or install failed" }
adb -s $AdbTarget shell monkey -p com.homedeck.client -c android.intent.category.LAUNCHER 1 | Out-Null

Write-Host ""
Write-Host "Clean restart complete." -ForegroundColor Green
