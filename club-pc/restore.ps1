<#
Puts a backup back. Everything recorded after that backup is removed from the app, so the present data is saved first.
On a new PC, run setup.ps1 before this.
#>
param([Parameter(Mandatory)][string]$File)
. "$PSScriptRoot\common.ps1"
Assert-Admin
$settingsFile = Join-Path $AppFolder 'appsettings.Production.json'
if (-not (Test-Path $settingsFile)) { throw 'The app is not installed on this PC yet. Run setup.ps1 first.' }
$File = (Resolve-Path $File).Path
$settings = Get-Content $settingsFile -Raw | ConvertFrom-Json
$master = "Server=$(Get-SqlServerName $settings.Setup.SqlInstance);Database=master;Integrated Security=True"
Assert-SqlAdmin $master

Write-Host "This replaces all data in the app with the backup from $((Get-Item $File).LastWriteTime)."
if ((Read-Host 'Type YES to go on') -cne 'YES') { Write-Host 'Nothing was changed.'; return }

$folder = $settings.Backup.Folder
$source = Join-Path $folder "restore-$PID.bak" # SQL Server may not read other folders
$before = Join-Path $folder "before-restore-$(Get-Date -Format 'yyyyMMdd-HHmmss').bak"
Copy-Item $File $source
Say 'Stopping the app and saving the present data'
Stop-Service $Service
try {
    Backup-Database $master $Database $before
    Say 'Putting the backup back'
    Restore-Database $master $Database $source
    Grant-AppAccess $master $Database $Account
} finally {
    Remove-Item $source -Force
    Start-Service $Service
}
[void](Wait-App)
Write-Host "`nDone. The data from before is in $before" -ForegroundColor Green
