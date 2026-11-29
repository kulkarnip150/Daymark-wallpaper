[CmdletBinding()]
param(
    [string] $ExecutablePath = (Join-Path $PSScriptRoot 'Daymark-wallpaper.exe'),
    [switch] $Remove
)

$ErrorActionPreference = 'Stop'
$sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$taskName = "Daymark-wallpaper-$sid"

if ($Remove) {
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
    Write-Host "Removed $taskName."
    return
}

$executable = (Get-Item -LiteralPath $ExecutablePath).FullName
if ([System.IO.Path]::GetExtension($executable) -ne '.exe' -or
    -not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw 'ExecutablePath must point to a published Windows executable.'
}

$command = [System.Security.SecurityElement]::Escape($executable)
$workingDirectory = [System.Security.SecurityElement]::Escape([System.IO.Path]::GetDirectoryName($executable))
$midnight = [DateTime]::Today.AddDays(1).ToString("yyyy-MM-dd'T'00:00:00", [System.Globalization.CultureInfo]::InvariantCulture)
$subscription = [System.Security.SecurityElement]::Escape(
    "<QueryList><Query Id='0' Path='System'><Select Path='System'>*[System[(Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1) or (Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=107)]]</Select></Query></QueryList>")

# InteractiveToken is required: wallpaper APIs must run in this user's desktop session.
$xml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo><Description>Refresh Daymark at local midnight, sign-in and resume.</Description></RegistrationInfo>
  <Triggers>
    <CalendarTrigger>
      <StartBoundary>$midnight</StartBoundary><Enabled>true</Enabled>
      <ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
    </CalendarTrigger>
    <LogonTrigger><Enabled>true</Enabled><UserId>$sid</UserId><Delay>PT10S</Delay></LogonTrigger>
    <EventTrigger><Enabled>true</Enabled><Subscription>$subscription</Subscription><Delay>PT10S</Delay></EventTrigger>
  </Triggers>
  <Principals>
    <Principal id="CurrentUser"><UserId>$sid</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <Enabled>true</Enabled>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT5M</ExecutionTimeLimit>
    <RestartOnFailure><Interval>PT1M</Interval><Count>3</Count></RestartOnFailure>
  </Settings>
  <Actions Context="CurrentUser">
    <Exec><Command>$command</Command><WorkingDirectory>$workingDirectory</WorkingDirectory></Exec>
  </Actions>
</Task>
"@

Register-ScheduledTask -TaskName $taskName -Xml $xml -Force | Out-Null
Write-Host "Registered $taskName for $executable. Run the executable once to set today's wallpaper."
