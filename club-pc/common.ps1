# Shared by setup.ps1 and restore.ps1. Plain ASCII, and works with the PowerShell that comes with Windows (5.1).
$ErrorActionPreference = 'Stop'
$Service = 'SnookerClub'
$Account = "NT SERVICE\$Service"
$Database = 'SnookerClubManagement'
$Site = 'http://localhost:5000'
$AppFolder = Join-Path "$env:ProgramFiles" 'SnookerClub'

function Say($text) { Write-Host "`n== $text" -ForegroundColor Cyan }

function Assert-Admin {
    $me = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Please run this in a PowerShell window opened with "Run as administrator".'
    }
}

# Runs a program and stops if it reports a failure.
function Invoke-Program([string]$program, [string[]]$arguments) {
    & $program @arguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "'$program $($arguments -join ' ')' failed (code $LASTEXITCODE). The reason is above." }
}

# The names of the SQL Servers on this PC.
function Get-SqlInstances {
    $key = Get-Item 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL' -ErrorAction SilentlyContinue
    if ($key) { $key.GetValueNames() }
}

function Select-SqlInstance([string]$wanted, [string[]]$found) {
    if (-not $found) { throw 'SQL Server is not installed on this PC. Install the free Express edition first.' }
    if ($wanted) {
        if ($found -notcontains $wanted) { throw "There is no SQL Server called '$wanted' on this PC. Found: $($found -join ', ')." }
        return $wanted
    }
    if ($found.Count -gt 1) { throw "This PC has more than one SQL Server: $($found -join ', '). Run this again with -SqlInstance and the name to use." }
    return $found[0]
}

function Get-SqlServerName([string]$instance) { if ($instance -eq 'MSSQLSERVER') { '.' } else { ".\$instance" } }
function Get-SqlServiceName([string]$instance) { if ($instance -eq 'MSSQLSERVER') { 'MSSQLSERVER' } else { "MSSQL`$$instance" } }

# Runs SQL as the person at the keyboard and returns the first value.
function Invoke-Sql([string]$connectionString, [string]$sql, [hashtable]$values = @{}) {
    $connection = New-Object System.Data.SqlClient.SqlConnection $connectionString
    try {
        $connection.Open()
        $command = $connection.CreateCommand()
        $command.CommandText = $sql
        $command.CommandTimeout = 600
        foreach ($name in $values.Keys) { [void]$command.Parameters.AddWithValue("@$name", $values[$name]) }
        return $command.ExecuteScalar()
    } finally { $connection.Dispose() }
}

function Assert-SqlAdmin([string]$master) {
    if ((Invoke-Sql $master "SELECT IS_SRVROLEMEMBER('sysadmin')") -ne 1) {
        throw 'Your Windows account may not manage SQL Server. Log in to Windows as the person who installed SQL Server and try again.'
    }
}

# Creates the database if needed and lets the app's own account use it, and nothing else.
function Grant-AppAccess([string]$master, [string]$database, [string]$account) {
    [void](Invoke-Sql $master @'
DECLARE @sql NVARCHAR(MAX);
IF DB_ID(@database) IS NULL BEGIN SET @sql = N'CREATE DATABASE ' + QUOTENAME(@database); EXEC (@sql); END
IF SUSER_ID(@account) IS NULL BEGIN SET @sql = N'CREATE LOGIN ' + QUOTENAME(@account) + N' FROM WINDOWS'; EXEC (@sql); END
SET @sql = N'USE ' + QUOTENAME(@database) + N';
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE sid = SUSER_SID(@account))
    CREATE USER ' + QUOTENAME(@account) + N' FOR LOGIN ' + QUOTENAME(@account) + N';
DECLARE @user SYSNAME = (SELECT name FROM sys.database_principals WHERE sid = SUSER_SID(@account));
IF @user <> ''dbo'' EXEC sp_addrolemember ''db_owner'', @user;';
EXEC sp_executesql @sql, N'@account SYSNAME', @account;
'@ @{ database = $database; account = $account })
}

function Backup-Database([string]$master, [string]$database, [string]$file) {
    [void](Invoke-Sql $master 'BACKUP DATABASE @database TO DISK = @file WITH INIT, CHECKSUM' @{ database = $database; file = $file })
}

# Checks the file before touching anything, then replaces the database with it.
function Restore-Database([string]$master, [string]$database, [string]$file) {
    [void](Invoke-Sql $master 'RESTORE VERIFYONLY FROM DISK = @file WITH CHECKSUM' @{ file = $file })
    [void](Invoke-Sql $master @'
DECLARE @data NVARCHAR(260), @log NVARCHAR(260), @dataTo NVARCHAR(520), @logTo NVARCHAR(520), @sql NVARCHAR(MAX);
-- The other PC may have kept its files in another folder.
DECLARE @files TABLE (LogicalName NVARCHAR(128), PhysicalName NVARCHAR(260), Type CHAR(1), FileGroupName NVARCHAR(128), Size NUMERIC(20,0), MaxSize NUMERIC(20,0),
    FileId BIGINT, CreateLSN NUMERIC(25,0), DropLSN NUMERIC(25,0), UniqueId UNIQUEIDENTIFIER, ReadOnlyLSN NUMERIC(25,0), ReadWriteLSN NUMERIC(25,0),
    BackupSizeInBytes BIGINT, SourceBlockSize INT, FileGroupId INT, LogGroupGUID UNIQUEIDENTIFIER, DifferentialBaseLSN NUMERIC(25,0),
    DifferentialBaseGUID UNIQUEIDENTIFIER, IsReadOnly BIT, IsPresent BIT, TDEThumbprint VARBINARY(32), SnapshotUrl NVARCHAR(360));
INSERT INTO @files EXEC sp_executesql N'RESTORE FILELISTONLY FROM DISK = @file', N'@file NVARCHAR(260)', @file;
SELECT @data = LogicalName FROM @files WHERE Type = 'D';
SELECT @log = LogicalName FROM @files WHERE Type = 'L';
SELECT @dataTo = CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS NVARCHAR(260)) + @database + N'.mdf',
       @logTo = CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS NVARCHAR(260)) + @database + N'_log.ldf';
IF DB_ID(@database) IS NOT NULL
BEGIN
    SELECT @dataTo = physical_name FROM sys.master_files WHERE database_id = DB_ID(@database) AND type = 0;
    SELECT @logTo = physical_name FROM sys.master_files WHERE database_id = DB_ID(@database) AND type = 1;
    SET @sql = N'ALTER DATABASE ' + QUOTENAME(@database) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE';
    EXEC (@sql);
END
BEGIN TRY
    RESTORE DATABASE @database FROM DISK = @file WITH REPLACE, CHECKSUM, MOVE @data TO @dataTo, MOVE @log TO @logTo;
END TRY
BEGIN CATCH
    IF EXISTS (SELECT 1 FROM sys.databases WHERE name = @database AND state = 0)
    BEGIN SET @sql = N'ALTER DATABASE ' + QUOTENAME(@database) + N' SET MULTI_USER'; EXEC (@sql); END;
    THROW;
END CATCH
SET @sql = N'ALTER DATABASE ' + QUOTENAME(@database) + N' SET MULTI_USER';
EXEC (@sql);
'@ @{ database = $database; file = $file })
}

# Waits until the app answers. Returns whether the first account still has to be made.
function Wait-App {
    for ($i = 0; $i -lt 60; $i++) {
        try { return (Invoke-RestMethod "$Site/api/setup" -TimeoutSec 5).needed } catch { Start-Sleep -Seconds 2 }
    }
    throw 'The app did not start. Open "Event Viewer", then Windows Logs > Application: the newest red lines give the reason.'
}
