[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $ExecutablePath
)

$ErrorActionPreference = 'Stop'
$installer = Join-Path $PSScriptRoot '..\Install-RefreshTask.ps1'
$sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$taskName = "Daymark-wallpaper-$sid"
if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
    throw "Refusing to overwrite an existing task: $taskName"
}
$directory = Join-Path ([System.IO.Path]::GetTempPath()) "Daymark refresh & XML-$([Guid]::NewGuid().ToString('N'))"
$testExecutable = Join-Path $directory 'Daymark-wallpaper.exe'

function Assert-Equal($Actual, $Expected) {
    if ($Actual -cne $Expected) {
        throw "Expected '$Expected', got '$Actual'."
    }
}

function Assert-UserSid($UserId, $ExpectedSid) {
    $actualSid = if ($UserId -match '^S-\d(-\d+)+$') {
        $UserId
    }
    else {
        $account = [System.Security.Principal.NTAccount]::new($UserId)
        $account.Translate([System.Security.Principal.SecurityIdentifier]).Value
    }
    Assert-Equal $actualSid $ExpectedSid
}

function Assert-TaskBoolean($Actual, [bool] $Expected, [bool] $Default) {
    $value = [string] $Actual
    if ([string]::IsNullOrWhiteSpace($value)) {
        $actualValue = $Default
    }
    elseif ($value -ceq 'true') {
        $actualValue = $true
    }
    elseif ($value -ceq 'false') {
        $actualValue = $false
    }
    else {
        throw "Expected a Boolean task setting, got '$value'."
    }

    if ($actualValue -ne $Expected) {
        throw "Expected task setting '$Expected', got '$actualValue'."
    }
}

try {
    New-Item -ItemType Directory -Path $directory | Out-Null
    Copy-Item -LiteralPath $ExecutablePath -Destination $testExecutable
    & $installer -ExecutablePath $testExecutable
    [xml] $task = Export-ScheduledTask -TaskName $taskName
    Assert-Equal $task.Task.Triggers.CalendarTrigger.ScheduleByDay.DaysInterval '1'
    $boundary = [DateTime]::Parse($task.Task.Triggers.CalendarTrigger.StartBoundary)
    Assert-Equal $boundary.TimeOfDay ([TimeSpan]::Zero)
    if ($boundary -le [DateTime]::Now) {
        throw 'The first midnight trigger must be in the future to avoid running during installation.'
    }
    Assert-UserSid $task.Task.Triggers.LogonTrigger.UserId $sid
    Assert-UserSid $task.Task.Principals.Principal.UserId $sid
    Assert-Equal $task.Task.Principals.Principal.LogonType 'InteractiveToken'
    $runLevel = $task.Task.Principals.Principal.RunLevel
    if ([string]::IsNullOrWhiteSpace($runLevel)) {
        # Task Scheduler may omit the default least-privilege value on export.
        $runLevel = 'LeastPrivilege'
    }
    Assert-Equal $runLevel 'LeastPrivilege'
    Assert-TaskBoolean $task.Task.Settings.StartWhenAvailable $true $false
    Assert-TaskBoolean $task.Task.Settings.WakeToRun $false $false
    Assert-TaskBoolean $task.Task.Settings.DisallowStartIfOnBatteries $false $true
    Assert-TaskBoolean $task.Task.Settings.StopIfGoingOnBatteries $false $true
    Assert-TaskBoolean $task.Task.Settings.RunOnlyIfNetworkAvailable $false $false
    Assert-Equal $task.Task.Settings.MultipleInstancesPolicy 'IgnoreNew'
    Assert-Equal $task.Task.Settings.ExecutionTimeLimit 'PT5M'
    Assert-Equal $task.Task.Settings.RestartOnFailure.Interval 'PT1M'
    Assert-Equal $task.Task.Settings.RestartOnFailure.Count '3'
    Assert-Equal $task.Task.Actions.Exec.Command $testExecutable
    Assert-Equal $task.Task.Actions.Exec.WorkingDirectory $directory
    Assert-Equal ([string] $task.Task.Actions.Exec.Arguments) ''
    [xml] $query = $task.Task.Triggers.EventTrigger.Subscription
    $xpath = $query.QueryList.Query.Select.InnerText
    if (-not $xpath.Contains("Microsoft-Windows-Power-Troubleshooter") -or
        -not $xpath.Contains("EventID=1") -or
        -not $xpath.Contains("Microsoft-Windows-Kernel-Power") -or
        -not $xpath.Contains("EventID=107")) {
        throw 'Missing resume events.'
    }
    try {
        Get-WinEvent -LogName System -FilterXPath $xpath -MaxEvents 1 | Out-Null
    }
    catch {
        # No matching historical event is valid; malformed XPath is not.
        if ($_.FullyQualifiedErrorId -notlike 'NoMatchingEventsFound*') {
            throw
        }
    }
    & $installer -ExecutablePath $testExecutable
    Assert-Equal @(Get-ScheduledTask -TaskName $taskName).Count 1
    Write-Host 'Refresh task registration, triggers, settings and reinstall passed. Wallpaper was not changed.'
}
finally {
    if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
        & $installer -Remove
    }
    if (Test-Path -LiteralPath $testExecutable) {
        Remove-Item -LiteralPath $testExecutable
    }
    if (Test-Path -LiteralPath $directory) {
        Remove-Item -LiteralPath $directory
    }
}
