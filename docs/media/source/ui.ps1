param([switch]$List, [string]$Invoke, [string]$Edit, [string]$Text, [string]$Combo, [string]$Item, [int]$Nth = 0)
# Drives the HomeDeck windows through UI Automation. $env:UIA_PID picks the process.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]
$root = $A::RootElement.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, [int]$env:UIA_PID)))
if (-not $root) { throw "no window" }
$all = @($root.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition))
function Get-Kind($e) { try { $e.Current.ControlType.ProgrammaticName.Replace('ControlType.','') } catch { '' } }
function Get-Val($e) { $p=$null; if ($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$p)) { $p.Current.Value } }
$edits = @($all | Where-Object { (Get-Kind $_) -eq 'Edit' })
$combos = @($all | Where-Object { (Get-Kind $_) -eq 'ComboBox' })
if ($List) {
  $o = $root.Current.BoundingRectangle
  foreach ($e in $all) { $k = Get-Kind $e; if ($e.Current.Name -or $k -in 'Edit','ComboBox') {
      $r = $e.Current.BoundingRectangle
      "{0} | {1} | v={2} | {3},{4}" -f $k, ($e.Current.Name -replace "`r?`n",' / '), (Get-Val $e), [int]($r.X-$o.X), [int]($r.Y-$o.Y) } }
}
if ($Invoke) {
  $t = @($all | Where-Object { $_.Current.Name -like $Invoke -and (Get-Kind $_) -eq 'Button' })[$Nth]
  if (-not $t) { throw "button not found: $Invoke" }
  $t.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); "invoked $($t.Current.Name)"
}
if ($Edit -ne '') {
  $t = $edits[[int]$Edit]
  $t.SetFocus(); $t.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Text); "set edit $Edit = $Text"
}
if ($Combo -ne '') {
  $c = $combos[[int]$Combo]
  $c.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 600
  $it = @($c.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition)) | Where-Object { (Get-Kind $_) -eq 'ListItem' -and $_.Current.Name -like $Item } | Select-Object -First 1
  if (-not $it) { throw "item not found: $Item" }
  $it.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300
  try { $c.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch {}
  "selected $($it.Current.Name)"
}

