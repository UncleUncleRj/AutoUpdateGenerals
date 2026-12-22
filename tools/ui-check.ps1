<#
.SYNOPSIS
Starts the app, waits for both rows to finish checking, optionally operates one control, prints what the window
shows, and closes the window.

.DESCRIPTION
Reads the window through UI Automation. Without -Click it clicks nothing. Each line is "<automation id> = <text>" (the app's own update strip adds AppUpdate.Status, AppUpdate.Progress and AppUpdate.Apply, or "AppUpdate = (hidden)" when there is none):
for Releases the selected item's text, for NewVersion "(hidden)" when it is not on screen, and a disabled
button has " (disabled)" after its text. It closes only the process it started.

With -Select, -Click and -WaitFor the order is: choose the release, click the button, wait, print.

.PARAMETER Exe
Path of the built AutoUpdateGenerals.App.exe.

.PARAMETER Settings
Optional settings file, passed to the app as --settings. Without it the app uses the real settings file.

.PARAMETER TimeoutSeconds
How long to wait for the window and for both rows to finish checking.

.PARAMETER Select
"<automation id>=<text>": before clicking, choose the item of that release box whose text starts with <text>.

.PARAMETER Click
Automation id of a button to invoke once, after the first check has finished (and after -Select).

.PARAMETER Confirm
With -Click: one second after the click (the app ignores a second click that comes sooner), check that the button reads "Confirm? ..." and invoke it again.

.PARAMETER WaitFor
"<automation id>=<text>": after clicking, wait until that element reads exactly that text, then print all lines.

.PARAMETER WaitTimeoutSeconds
How long -WaitFor may take. A download of about 31 MB counts, so the default is generous.
#>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$Settings,
    [int]$TimeoutSeconds = 60,
    [string]$Select,
    [string]$Click,
    [switch]$Confirm,
    [string]$WaitFor,
    [int]$WaitTimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$checking = "Checking$([char]0x2026)"
$games = 'Generals', 'ZeroHour'
$appUpdateParts = 'Status', 'Progress', 'Apply'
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
    if ($id -eq 'AppUpdate.Progress') {
        $pattern = $null
        if ($element.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern, [ref]$pattern)) {
            return '{0:P0}' -f ($pattern.Current.Value / $pattern.Current.Maximum)
        }
        return $element.Current.Name
    }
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

function Split-Spec([string]$spec, [string]$name) {
    $pair = $spec -split '=', 2
    if ($pair.Count -ne 2 -or -not $pair[0] -or -not $pair[1]) { throw "-$name must look like <automation id>=<text>, not '$spec'." }
    return $pair
}

function Get-Element([System.Windows.Automation.AutomationElement]$window, [string]$id) {
    $byId = Get-ElementsById $window
    if (-not $byId.ContainsKey($id)) { throw "No element with automation id '$id'." }
    return $byId[$id]
}

function Invoke-Button([System.Windows.Automation.AutomationElement]$window, [string]$id) {
    # A row enables its buttons a moment after its status settles.
    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    $element = Get-Element $window $id
    while (-not $element.Current.IsEnabled -and [DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 100
        $element = Get-Element $window $id
    }
    if (-not $element.Current.IsEnabled) { throw "'$id' is disabled." }
    $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Select-ReleaseItem([System.Windows.Automation.AutomationElement]$window, [int]$processId, [string]$spec) {
    $id, $text = Split-Spec $spec 'Select'
    $combo = Get-Element $window $id
    $expand = $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    $itemType = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ControlTypeProperty), ([System.Windows.Automation.ControlType]::ListItem)
    $item = $null
    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    while (-not $item -and [DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 200
        $candidates = @($combo.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemType))
        if ($candidates.Count -eq 0) {
            # The drop-down list can live in its own top-level window of the same process.
            $ownedBy = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $processId
            foreach ($top in [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $ownedBy)) {
                $candidates += @($top.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemType))
            }
        }
        $item = $candidates | Where-Object { $_.Current.Name.StartsWith($text) } | Select-Object -First 1
    }
    if (-not $item) { throw "'$id' has no item starting with '$text'." }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $expand.Collapse()
}

function Write-Lines([System.Windows.Automation.AutomationElement]$window) {
    $byId = Get-ElementsById $window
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

    $update = $appUpdateParts | Where-Object { $byId.ContainsKey("AppUpdate.$_") }
    if (-not $update) {
        'AppUpdate = (hidden)'
    }
    else {
        foreach ($part in $appUpdateParts) {
            $id = "AppUpdate.$part"
            if ($byId.ContainsKey($id)) { "$id = $(Get-DisplayText $id $byId[$id])".TrimEnd() }
        }
    }
}

$arguments = @()
if ($Settings) { $arguments = @('--settings', ('"{0}"' -f $Settings)) }

$process = $null
try {
    $process = if ($arguments) { Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru } else { Start-Process -FilePath $Exe -PassThru }
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    $mainWindow = New-Object System.Windows.Automation.AndCondition -ArgumentList (,[System.Windows.Automation.Condition[]]@(
        (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $process.Id),
        (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ControlTypeProperty), ([System.Windows.Automation.ControlType]::Window)),
        (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), 'Generals Auto-Updater')))

    $window = $null
    $byId = @{}
    $ready = $false
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($process.HasExited) { throw "The app exited early with code $($process.ExitCode)." }
        # The process also owns hidden top-level windows; look the main window up again until its controls show.
        $window = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, $mainWindow)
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

    if ($Select) {
        Select-ReleaseItem $window $process.Id $Select
        Start-Sleep -Milliseconds 500
    }

    if ($Click) {
        Invoke-Button $window $Click
        if ($Confirm) {
            Start-Sleep -Milliseconds 1000
            $label = (Get-Element $window $Click).Current.Name
            if (-not $label.StartsWith('Confirm?')) { throw "After the first click '$Click' reads '$label', not 'Confirm? ...'." }
            Invoke-Button $window $Click
        }
    }

    if ($WaitFor) {
        $waitId, $waitText = Split-Spec $WaitFor 'WaitFor'
        # Give the click time to reach the window, so text that is already showing is not mistaken for the result.
        if ($Click) { Start-Sleep -Milliseconds 1000 }
        $waitDeadline = [DateTime]::UtcNow.AddSeconds($WaitTimeoutSeconds)
        $reached = $false
        while ([DateTime]::UtcNow -lt $waitDeadline) {
            if ($process.HasExited) { throw "The app exited early with code $($process.ExitCode)." }
            $element = (Get-ElementsById $window)[$waitId]
            if ($element -and (Get-DisplayText $waitId $element) -eq $waitText) { $reached = $true; break }
            Start-Sleep -Milliseconds 250
        }
        if (-not $reached) {
            Write-Lines $window
            throw "Timed out after $WaitTimeoutSeconds seconds waiting for $waitId to read '$waitText'."
        }
    }

    Write-Lines $window
}
finally {
    if ($process -and -not $process.HasExited) {
        [void]$process.CloseMainWindow()
        # An install that is still copying files must be allowed to finish before the process is stopped.
        if (-not $process.WaitForExit(60000)) { $process.Kill() }
    }
}
