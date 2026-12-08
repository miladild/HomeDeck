param(
    [string]$Configuration = "Debug",
    [string]$FrameworkClient = "net10.0-android",
    [string]$AdbTarget = "",
    [string]$AvdName = "",
    [string]$Port = ""
)

# Settings: command-line parameter, then environment variable, then the built-in default.
#   -AdbTarget / HOMEDECK_ADB_TARGET   (default emulator-5554)
#   -AvdName   / HOMEDECK_AVD          (default: the first AVD that emulator -list-avds reports)
#   -Port      / HOMEDECK_PORT         (default 8910)

$ErrorActionPreference = "Stop"

function Step($text) {
    Write-Host ""
    Write-Host "==> $text" -ForegroundColor Yellow
}

function Resolve-Setting([string]$Value, [string]$EnvName, [string]$Default) {
    if ($Value) { return $Value }
    $fromEnv = [Environment]::GetEnvironmentVariable($EnvName)
    if ($fromEnv -and $fromEnv.Trim()) { return $fromEnv.Trim() }
    return $Default
}

# Same rule as the host app: a missing value gives 8910, an invalid one gives 8910 with a warning.
function Resolve-Port([string]$Value, [string]$Source) {
    if (-not $Value) { return 8910 }
    $trimmed = $Value.Trim()
    if ($trimmed -match '^\d{1,5}$' -and [int]$trimmed -ge 1 -and [int]$trimmed -le 65535) {
        return [int]$trimmed
    }
    Write-Warning "Ignoring $Source '$Value': it must be a port number from 1 to 65535. Using 8910."
    return 8910
}

# Finds adb or emulator on PATH, then under ANDROID_HOME or ANDROID_SDK_ROOT.
function Resolve-AndroidTool([string]$Name) {
    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    $folder = if ($Name -eq "adb") { "platform-tools" } else { "emulator" }
    foreach ($root in @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT)) {
        if (-not $root) { continue }
        foreach ($file in @("$Name.exe", $Name)) {
            $candidate = Join-Path (Join-Path $root $folder) $file
            if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
        }
    }
    throw "Cannot find '$Name'. Add the Android SDK $folder folder to PATH, or set ANDROID_HOME (or ANDROID_SDK_ROOT) to the SDK folder."
}

$AdbTarget = Resolve-Setting $AdbTarget "HOMEDECK_ADB_TARGET" "emulator-5554"
$AvdName = Resolve-Setting $AvdName "HOMEDECK_AVD" ""
$Port = if ($Port) { Resolve-Port $Port "-Port" } else { Resolve-Port $env:HOMEDECK_PORT "HOMEDECK_PORT" }
# The host is started from this shell, so it inherits the port the script frees.
$env:HOMEDECK_PORT = "$Port"

$adb = Resolve-AndroidTool "adb"

$repo = Split-Path -Parent $PSScriptRoot
$hostProj = Join-Path $repo "src/HomeDeck.Host/HomeDeck.Host.csproj"
$clientProj = Join-Path $repo "src/HomeDeck.Client/HomeDeck.Client.csproj"
$testProjects = @(
    (Join-Path $repo "tests/HomeDeck.Core.Tests/HomeDeck.Core.Tests.csproj"),
    (Join-Path $repo "tests/HomeDeck.Networking.Tests/HomeDeck.Networking.Tests.csproj"))

Step "Killing stale host and freeing port $Port"
Get-Process -Name HomeDeck.Host -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$listeners = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
foreach ($l in $listeners) {
    Stop-Process -Id $l.OwningProcess -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Seconds 1

Step "Ensuring Android emulator is up"
# adb reports an absent device through its output and exit code, not by throwing.
$adbOnline = $false
try { $adbOnline = "$(& $adb -s $AdbTarget get-state 2>$null)".Trim() -eq "device" } catch {}
if (-not $adbOnline) {
    $emulator = Resolve-AndroidTool "emulator"
    if (-not $AvdName) {
        $AvdName = & $emulator -list-avds | Where-Object { $_ -and $_ -notmatch '\s' } | Select-Object -First 1
        if (-not $AvdName) { throw "No Android virtual device found. Create one, or pass -AvdName or set HOMEDECK_AVD." }
    }
    Start-Process -FilePath $emulator -ArgumentList @("-avd",$AvdName,"-no-snapshot-save","-no-boot-anim")
}
$deviceOnline = $false
for ($i = 0; $i -lt 60; $i++) {
    try {
        $state = (& $adb -s $AdbTarget get-state 2>$null).Trim()
        if ($state -eq "device") { $deviceOnline = $true; break }
    } catch {}
    Start-Sleep -Seconds 1
}
if (-not $deviceOnline) { throw "ADB target not online: $AdbTarget" }

$booted = $false
for ($i = 0; $i -lt 80; $i++) {
    $v = "$(& $adb -s $AdbTarget shell getprop sys.boot_completed 2>$null)".Trim()
    if ($v -eq "1") { $booted = $true; break }
    Start-Sleep -Seconds 2
}
if (-not $booted) { throw "Android boot did not complete on $AdbTarget" }

Step "Running tests"
foreach ($testProject in $testProjects) {
    dotnet test "$testProject" -c $Configuration -nologo -v:m
    if ($LASTEXITCODE -ne 0) { throw "Tests failed: $testProject" }
}

Step "Building host and starting host on port $Port"
dotnet build "$hostProj" -c $Configuration -nologo -v:m
if ($LASTEXITCODE -ne 0) { throw "Host build failed" }
Start-Process -FilePath "dotnet" -ArgumentList @("run","--project",$hostProj,"--no-build","-c",$Configuration)
Start-Sleep -Seconds 2

Step "Building, installing and launching Android client"
dotnet build "$clientProj" -c $Configuration -f $FrameworkClient -t:Install "-p:AdbTarget=-s $AdbTarget" -nologo -v:m
if ($LASTEXITCODE -ne 0) { throw "Client build or install failed" }
& $adb -s $AdbTarget shell monkey -p com.homedeck.client -c android.intent.category.LAUNCHER 1 | Out-Null
# monkey reports success even if the app crashes on start, so confirm it is still running.
Start-Sleep -Seconds 8
if (-not "$(& $adb -s $AdbTarget shell pidof com.homedeck.client)".Trim()) {
    throw "The app closed right after launch. Run 'adb uninstall com.homedeck.client' and try again."
}

Write-Host ""
Write-Host "Clean restart complete." -ForegroundColor Green
