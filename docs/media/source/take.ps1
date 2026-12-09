# One continuous take: pair the phone, open a page and go back, then add a button in the PC editor.
# Everything runs on scratch data; the only tiles pressed on the phone are navigation tiles (a page folder and Back).
param([string]$Out, [string]$Data = 'H:\demo-data', [string]$HostExe)
. "$PSScriptRoot\lib.ps1"
$ErrorActionPreference = 'Stop'
Get-Process HomeDeck.Host -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
Remove-Item "$Data\paired-devices.json" -ErrorAction SilentlyContinue
Copy-Item "$Out\..\..\demo-data\pages.json" "$Data\pages.json" -Force
$env:HOMEDECK_DATA_DIR = $Data
$p = Start-Process $HostExe -PassThru; $p.Id | Set-Content "$Out\..\host.pid"
$h = Wait-Window $p.Id; Start-Sleep 5
Place-Window $h 40 30 1480 1060
Phone-Key 3; & $Adb -s emulator-5554 shell pm clear com.homedeck.client | Out-Null
& $Adb -s emulator-5554 shell monkey -p com.homedeck.client -c android.intent.category.LAUNCHER 1 | Out-Null
Start-Sleep 5; Phone-Demo | Out-Null
$hp = $p.Id

$pc = Start-PcRec $h "$Out\pcframes" 52
$ph = Start-PhoneRec 50
Start-Marks; Start-Sleep 1.8
Mark '1  Open the phone app and tap Connect'; Phone-Tap 540 1511; Start-Sleep 2.6
Mark '2  On the PC, click Pair phone'; Ui $hp @{Invoke='*Pair phone*'} | Out-Null; Start-Sleep 2.4
$code = (Ui $hp @{List=$true} | Select-String '^Text \| (\d{6}) ').Matches[0].Groups[1].Value
Mark '3  Type the 6-digit code on the phone'; Phone-Tap 540 1409; Start-Sleep 0.8; Phone-Digits $code; Start-Sleep 0.8
Phone-Tap 540 1420; Start-Sleep 3.2
Mark 'Paired. The deck is now on the phone'; Ui $hp @{Invoke='Close'; Nth=1} | Out-Null; Start-Sleep 2.6
Mark 'Tap a folder tile to open a page, and Back to return'; Phone-Tap 290 667; Start-Sleep 2.2; Phone-Tap 290 667; Start-Sleep 2.0
Mark '4  Edit the deck on the PC: Edit, then Add button'; Ui $hp @{Invoke='*Edit*'} | Out-Null; Start-Sleep 1.6
Ui $hp @{Invoke='+ Add button'} | Out-Null; Start-Sleep 2.2
Mark '5  Give it a name, an icon and a colour'
Ui $hp @{Edit='0'; Text='Notes'} | Out-Null; Start-Sleep 1.1
Ui $hp @{Edit='1'; Text='📝'} | Out-Null; Start-Sleep 1.1
Ui $hp @{Edit='2'; Text='#2EAD6B'} | Out-Null; Start-Sleep 1.6
Mark '6  Choose what it does when pressed'
Ui $hp @{Combo='0'; Item='Open a program*'} | Out-Null; Start-Sleep 1.4
Ui $hp @{Edit='3'; Text='https://example.com'} | Out-Null; Start-Sleep 1.4
Mark '7  Save: the new button appears on the phone at once'
Ui $hp @{Invoke='*Save action*'} | Out-Null; Start-Sleep 3.6
Mark 'Done'; Ui $hp @{Invoke='*Done editing*'} | Out-Null; Start-Sleep 2.2
Save-Marks "$Out\marks.json"
$pc.WaitForExit(70000) | Out-Null; Save-PcRec "$Out\pcframes" "$Out\pc.mp4"
$ph.WaitForExit(70000) | Out-Null
Pull-PhoneRec "$Out\phone.mp4"
Phone-DemoOff
"code used: $code"; Get-ChildItem $Out | Select-Object Name, Length
