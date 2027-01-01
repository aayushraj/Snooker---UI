<#
Installs or updates the Snooker Club app on the club PC. Safe to run again: the database is kept.

  -SqlInstance     Only needed if the PC has more than one SQL Server, for example SQLEXPRESS
  -CopyBackupsTo   A second place for the backups, for example a USB drive or a OneDrive folder
#>
param([string]$SqlInstance, [string]$CopyBackupsTo)
. "$PSScriptRoot\common.ps1"
Assert-Admin
$code = Split-Path $PSScriptRoot
$new = Join-Path $env:TEMP "SnookerClub-new-$PID"
$settingsFile = Join-Path $AppFolder 'appsettings.Production.json'

Say 'Checking this PC'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -or -not (dotnet --list-sdks | Where-Object { $_ -like '10.*' })) {
    throw 'The .NET 10 SDK is missing. Install it, open a new PowerShell window and run this again.'
}
if (-not (Get-Command node -ErrorAction SilentlyContinue) -or [int]((node --version) -replace '^v(\d+).*', '$1') -lt 22) {
    throw 'Node.js 22 or newer is missing. Install it, open a new PowerShell window and run this again.'
}
$old = if (Test-Path $settingsFile) { Get-Content $settingsFile -Raw | ConvertFrom-Json }
if (-not $SqlInstance -and $old) { $SqlInstance = $old.Setup.SqlInstance }
if (-not $CopyBackupsTo -and $old) { $CopyBackupsTo = $old.Backup.CopyTo }
$SqlInstance = Select-SqlInstance $SqlInstance @(Get-SqlInstances)
$server = Get-SqlServerName $SqlInstance
$sqlService = Get-SqlServiceName $SqlInstance
$master = "Server=$server;Database=master;Integrated Security=True"
Start-Service $sqlService
Assert-SqlAdmin $master
$existing = Get-Service $Service -ErrorAction SilentlyContinue
if ((-not $existing -or $existing.Status -ne 'Running') -and (Get-NetTCPConnection -LocalPort 5000 -State Listen -ErrorAction SilentlyContinue)) {
    throw 'Another program is using port 5000. If you started the app by hand, close that window and run this again.'
}
Write-Host "Using SQL Server '$SqlInstance'."

Say 'Building the app (several minutes the first time; the old version keeps running)'
Push-Location (Join-Path $code 'frontend')
try {
    Invoke-Program 'npm.cmd' @('ci', '--no-audit', '--no-fund')
    Invoke-Program 'npm.cmd' @('run', 'build')
} finally { Pop-Location }
Invoke-Program 'dotnet' @('publish', (Join-Path $code 'backend'), '-c', 'Release', '-o', $new)
Copy-Item (Join-Path $code 'frontend\out') (Join-Path $new 'wwwroot') -Recurse

Say 'Preparing the service, the database and the backup folder'
$exe = Join-Path $AppFolder 'SnookerClubApi.exe'
if (-not $existing) {
    New-Service -Name $Service -BinaryPathName "`"$exe`"" -DisplayName 'Snooker Club' -DependsOn $sqlService -StartupType Automatic | Out-Null
}
Invoke-Program 'sc.exe' @('config', $Service, 'obj=', $Account, 'start=', 'delayed-auto', 'depend=', $sqlService)
Invoke-Program 'sc.exe' @('failure', $Service, 'reset=', '86400', 'actions=', 'restart/10000/restart/30000/restart/60000')
if (-not [Diagnostics.EventLog]::SourceExists($Service)) { [Diagnostics.EventLog]::CreateEventSource($Service, 'Application') }

# The backups hold customers' names and the staff accounts, so only Windows administrators and the two services may open them.
$backups = Join-Path $env:SystemDrive 'SnookerClubBackups'
New-Item $backups -ItemType Directory -Force | Out-Null
$sqlAccount = "NT SERVICE\$sqlService"
Invoke-Program 'icacls.exe' @($backups, '/inheritance:r', '/grant:r', '*S-1-5-32-544:(OI)(CI)F', '*S-1-5-18:(OI)(CI)F', "${sqlAccount}:(OI)(CI)M", "${Account}:(OI)(CI)M")
if ($CopyBackupsTo) {
    New-Item $CopyBackupsTo -ItemType Directory -Force | Out-Null
    Invoke-Program 'icacls.exe' @($CopyBackupsTo, '/grant', "${Account}:(OI)(CI)M")
}

if ($existing) {
    Say 'Stopping the old version and saving a backup'
    Stop-Service $Service
}
Grant-AppAccess $master $Database $Account
if ($existing) { Backup-Database $master $Database (Join-Path $backups "SnookerClub-$(Get-Date -Format 'yyyyMMdd-HHmmss').bak") }

@{
    # Only this PC can reach the app directly. Phones come in through the public link.
    Urls = $Site
    ConnectionStrings = @{ DefaultConnection = "Server=$server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True" }
    Frontend = @{ Path = 'wwwroot' }
    Backup = @{ Folder = $backups; CopyTo = $CopyBackupsTo }
    Setup = @{ SqlInstance = $SqlInstance }
} | ConvertTo-Json | Set-Content (Join-Path $new 'appsettings.Production.json') -Encoding UTF8

Say 'Putting the new version in place'
if (Test-Path $AppFolder) { Remove-Item $AppFolder -Recurse -Force }
Copy-Item $new $AppFolder -Recurse
Remove-Item $new -Recurse -Force

# A sleeping PC would cut everybody off. The screen may still switch off.
Invoke-Program 'powercfg.exe' @('/change', 'standby-timeout-ac', '0')
Invoke-Program 'powercfg.exe' @('/change', 'hibernate-timeout-ac', '0')

Say 'Starting'
Start-Service $Service
$first = Wait-App
Write-Host "`nReady. The app runs by itself from now on, also after a restart of the PC." -ForegroundColor Green
Write-Host "Backups: $backups"
if ($CopyBackupsTo) { Write-Host "Second copy: $CopyBackupsTo" }
else { Write-Host 'There is no second copy of the backups yet. If this disk breaks, they are lost too. See club-pc\README.md.' -ForegroundColor Yellow }
if ($first) { Write-Host 'Now create the first account in the browser.' }
Start-Process $Site
