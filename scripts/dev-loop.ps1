param(
    [string]$Configuration = "Debug",
    [string]$FrameworkClient = "net10.0-android",
    [string]$AdbTarget = "emulator-5554",
    [switch]$NoClientLaunch
)

$ErrorActionPreference = "Stop"

function Step($text) {
    Write-Host ""
    Write-Host "==> $text" -ForegroundColor Cyan
}

$repo = Split-Path -Parent $PSScriptRoot
$hostProj = Join-Path $repo "src/HomeDeck.Host/HomeDeck.Host.csproj"
$clientProj = Join-Path $repo "src/HomeDeck.Client/HomeDeck.Client.csproj"
$testProjects = @(
    (Join-Path $repo "tests/HomeDeck.Core.Tests/HomeDeck.Core.Tests.csproj"),
    (Join-Path $repo "tests/HomeDeck.Networking.Tests/HomeDeck.Networking.Tests.csproj"))

Step "1/5 Running unit tests"
foreach ($testProject in $testProjects) {
    dotnet test "$testProject" -c $Configuration -nologo -v:m
    if ($LASTEXITCODE -ne 0) { throw "Tests failed: $testProject" }
}

Step "2/5 Building host"
dotnet build "$hostProj" -c $Configuration -nologo -v:m
if ($LASTEXITCODE -ne 0) { throw "Host build failed" }

Step "3/5 Starting host"
$existing = Get-NetTCPConnection -LocalPort 8910 -State Listen -ErrorAction SilentlyContinue
if ($existing) {
    Write-Warning "Port 8910 already in use. Run scripts/dev-clean-restart.ps1 first if needed."
} else {
    Start-Process -FilePath "dotnet" -ArgumentList @("run","--project",$hostProj,"--no-build","-c",$Configuration)
    Start-Sleep -Seconds 2
}

if ($NoClientLaunch) {
    Step "4/5 Building Android client"
    dotnet build "$clientProj" -c $Configuration -f $FrameworkClient -nologo -v:m
    if ($LASTEXITCODE -ne 0) { throw "Client build failed" }
} else {
    Step "4/5 Waiting for $AdbTarget"
    $deviceOnline = $false
    for ($i = 0; $i -lt 30; $i++) {
        try {
            $state = (adb -s $AdbTarget get-state 2>$null).Trim()
            if ($state -eq "device") { $deviceOnline = $true; break }
        } catch {}
        Start-Sleep -Seconds 1
    }
    if (-not $deviceOnline) { throw "ADB target not online: $AdbTarget" }

    $booted = $false
    for ($i = 0; $i -lt 60; $i++) {
        $v = "$(adb -s $AdbTarget shell getprop sys.boot_completed 2>$null)".Trim()
        if ($v -eq "1") { $booted = $true; break }
        Start-Sleep -Seconds 2
    }
    if (-not $booted) { throw "Android device boot not completed: $AdbTarget" }

    Step "5/5 Building, installing and launching Android client"
    dotnet build "$clientProj" -c $Configuration -f $FrameworkClient -t:Install "-p:AdbTarget=-s $AdbTarget" -nologo -v:m
    if ($LASTEXITCODE -ne 0) { throw "Client build or install failed" }
    adb -s $AdbTarget shell monkey -p com.homedeck.client -c android.intent.category.LAUNCHER 1 | Out-Null
}

Write-Host ""
Write-Host "Done. Host + client loop complete." -ForegroundColor Green
