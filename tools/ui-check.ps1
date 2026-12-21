<#
.SYNOPSIS
Starts the app, waits for both rows to finish checking, prints what the window shows, and closes the window.

.DESCRIPTION
Reads the window through UI Automation. It clicks nothing. Each line is "<automation id> = <text>":
for Releases the selected item's text, for NewVersion "(hidden)" when it is not on screen, and a disabled
button has " (disabled)" after its text. It closes only the process it started.

.PARAMETER Exe
Path of the built AutoUpdateGenerals.App.exe.

.PARAMETER Settings
Optional settings file, passed to the app as --settings. Without it the app uses the real settings file.

.PARAMETER TimeoutSeconds
How long to wait for the window and for both rows to finish checking.
#>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$Settings,
    [int]$TimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$checking = "Checking$([char]0x2026)"
$games = 'Generals', 'ZeroHour'
$parts = 'Folder', 'Browse', 'Releases', 'NewVersion', 'Recheck', 'Status', 'Installed', 'Action', 'Uninstall', 'Play'

function Get-ElementsById([System.Windows.Automation.AutomationElement]$window) {
    $found = @{}
    $all = $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($element in $all) {
        $id = $element.Current.AutomationId
        if ($id -and -not $found.ContainsKey($id)) { $found[$id] = $element }
    }
    return $found
}

function Get-ReleaseText([System.Windows.Automation.AutomationElement]$combo) {
    $pattern = $null
    if ($combo.TryGetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern, [ref]$pattern)) {
        $selected = $pattern.Current.GetSelection()
        if ($selected.Count -gt 0) { return $selected[0].Current.Name }
        return ''
    }
    if ($combo.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$pattern)) {
        return $pattern.Current.Value
    }
    return $combo.Current.Name
}

function Get-DisplayText([string]$id, [System.Windows.Automation.AutomationElement]$element) {
    if ($id -like '*.Releases') { return Get-ReleaseText $element }
    $text = $element.Current.Name
    if ($id -like '*.NewVersion') {
        if ($element.Current.IsOffscreen) { return '(hidden)' }
        return $text
    }
    if ($element.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and -not $element.Current.IsEnabled) {
        return "$text (disabled)"
    }
    return $text
}

$arguments = @()
if ($Settings) { $arguments = @('--settings', ('"{0}"' -f $Settings)) }

$process = $null
try {
    $process = if ($arguments) { Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru } else { Start-Process -FilePath $Exe -PassThru }
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)

    $window = $null
    $byId = @{}
    $ready = $false
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($process.HasExited) { throw "The app exited early with code $($process.ExitCode)." }
        if (-not $window) {
            $condition = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $process.Id
            $window = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, $condition)
        }
        if ($window) {
            $byId = Get-ElementsById $window
            $statuses = $games | ForEach-Object { "$_.Status" }
            if (($statuses | Where-Object { -not $byId.ContainsKey($_) }).Count -eq 0 -and
                ($statuses | Where-Object { $byId[$_].Current.Name -eq $checking }).Count -eq 0) {
                $ready = $true
                break
            }
        }
        Start-Sleep -Milliseconds 250
    }
    if (-not $ready) { throw "Timed out after $TimeoutSeconds seconds waiting for both rows to finish checking." }

    foreach ($game in $games) {
        foreach ($part in $parts) {
            $id = "$game.$part"
            if ($byId.ContainsKey($id)) {
                $text = Get-DisplayText $id $byId[$id]
            }
            elseif ($part -eq 'NewVersion') {
                $text = '(hidden)'
            }
            else {
                $text = '(not found)'
            }
            "$id = $text".TrimEnd()
        }
    }
}
finally {
    if ($process -and -not $process.HasExited) {
        [void]$process.CloseMainWindow()
        if (-not $process.WaitForExit(5000)) { $process.Kill() }
    }
}
