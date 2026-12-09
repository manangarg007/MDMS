<#
.SYNOPSIS
    Cleans up expired MDMS telemetry, transient auth/mail records, and audit logs
    using the retention windows configured in EnterpriseSettings.

.DESCRIPTION
    Reads DataRetentionDays and AuditLogRetentionDays from PostgreSQL ("EnterpriseSettings")
    and deletes records older than those thresholds inside a single transaction.
    Master records (Users, Zones, Meters) and financial records (Bills, PaymentTransactions)
    are preserved.

.PARAMETER ConnectionString
    PostgreSQL connection string (libpq or Npgsql Host=...;Port=...;Database=...;Username=...;Password=...).
    Defaults to $env:ConnectionStrings__DefaultConnection.

.PARAMETER DryRun
    Prints the configured retention windows and matching row counts without deleting any rows.

.EXAMPLE
    .\scripts\retention-cleanup.ps1 -DryRun

.EXAMPLE
    $env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=secret"
    .\scripts\retention-cleanup.ps1
#>
[CmdletBinding()]
param(
    [string]$ConnectionString = $env:ConnectionStrings__DefaultConnection,
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
    throw "ConnectionString is required. Pass -ConnectionString or set `$env:ConnectionStrings__DefaultConnection."
}

if (-not (Get-Command psql -ErrorAction SilentlyContinue)) {
    throw "PostgreSQL CLI 'psql' was not found in PATH. Install PostgreSQL client tools or run inside the postgres container."
}

function Convert-ToLibpqUri {
    param([Parameter(Mandatory = $true)][string]$Raw)

    if ($Raw.StartsWith("postgres://", [StringComparison]::OrdinalIgnoreCase) -or
        $Raw.StartsWith("postgresql://", [StringComparison]::OrdinalIgnoreCase)) {
        return $Raw
    }

    $parts = @{}
    foreach ($segment in $Raw.Split(';', [StringSplitOptions]::RemoveEmptyEntries)) {
        $idx = $segment.IndexOf('=')
        if ($idx -gt 0) {
            $key = $segment.Substring(0, $idx).Trim().ToLowerInvariant()
            $val = $segment.Substring($idx + 1).Trim().Trim('"')
            $parts[$key] = $val
        }
    }

    $dbHost = if ($parts.ContainsKey("host")) { $parts["host"] } elseif ($parts.ContainsKey("server")) { $parts["server"] } else { "localhost" }
    $dbPort = if ($parts.ContainsKey("port")) { $parts["port"] } else { "5432" }
    $dbName = if ($parts.ContainsKey("database")) { $parts["database"] } else { "mdms_db" }
    $dbUser = if ($parts.ContainsKey("username")) { $parts["username"] } elseif ($parts.ContainsKey("user id")) { $parts["user id"] } else { "postgres" }
    $dbPass = if ($parts.ContainsKey("password")) { $parts["password"] } else { "" }

    $env:PGPASSWORD = $dbPass
    return "host=$dbHost port=$dbPort dbname=$dbName user=$dbUser"
}

$psqlTarget = Convert-ToLibpqUri -Raw $ConnectionString

$settingsSql = @'
SELECT COALESCE(MAX("DataRetentionDays"), 365), COALESCE(MAX("AuditLogRetentionDays"), 730)
FROM "EnterpriseSettings";
'@

$settingsLine = (& psql "$psqlTarget" -t -A -F "," -v ON_ERROR_STOP=1 -c $settingsSql).Trim()
if ([string]::IsNullOrWhiteSpace($settingsLine)) {
    throw "Failed to read EnterpriseSettings from PostgreSQL."
}

$split = $settingsLine.Split(',')
$dataRetentionDays = [Math]::Max(1, [int]$split[0])
$auditRetentionDays = [Math]::Max(1, [int]$split[1])

Write-Host "MDMS Retention Cleanup"
Write-Host "  DataRetentionDays     : $dataRetentionDays"
Write-Host "  AuditLogRetentionDays : $auditRetentionDays"
Write-Host "  Mode                  : $(if ($DryRun) { 'DRY RUN (no changes)' } else { 'EXECUTE' })"

$countSql = @"
SELECT 'AuditLogs', COUNT(*) FROM "AuditLogs" WHERE "TimestampUtc" < NOW() - make_interval(days => $auditRetentionDays)
UNION ALL
SELECT 'MeterReadings', COUNT(*) FROM "MeterReadings" WHERE "ReadingTimestampUtc" < NOW() - make_interval(days => $dataRetentionDays)
UNION ALL
SELECT 'Notifications', COUNT(*) FROM "Notifications" WHERE "CreatedAtUtc" < NOW() - make_interval(days => $dataRetentionDays)
UNION ALL
SELECT 'MailMessages', COUNT(*) FROM "MailMessages" WHERE "SentAtUtc" < NOW() - make_interval(days => $dataRetentionDays)
UNION ALL
SELECT 'PasswordResetTokens', COUNT(*) FROM "PasswordResetTokens" WHERE "ExpiresAtUtc" < NOW() - make_interval(days => $dataRetentionDays)
UNION ALL
SELECT 'RefreshTokens', COUNT(*) FROM "RefreshTokens" WHERE "ExpiresAtUtc" < NOW() - make_interval(days => $dataRetentionDays);
"@

Write-Host "`nEligible records:"
& psql "$psqlTarget" -t -A -F ": " -v ON_ERROR_STOP=1 -c $countSql

if ($DryRun) {
    Write-Host "`nDry run complete. No records were deleted."
    exit 0
}

$deleteSql = @"
BEGIN;
DELETE FROM "AuditLogs" WHERE "TimestampUtc" < NOW() - make_interval(days => $auditRetentionDays);
DELETE FROM "MeterReadings" WHERE "ReadingTimestampUtc" < NOW() - make_interval(days => $dataRetentionDays);
DELETE FROM "Notifications" WHERE "CreatedAtUtc" < NOW() - make_interval(days => $dataRetentionDays);
DELETE FROM "MailMessages" WHERE "SentAtUtc" < NOW() - make_interval(days => $dataRetentionDays);
DELETE FROM "PasswordResetTokens" WHERE "ExpiresAtUtc" < NOW() - make_interval(days => $dataRetentionDays);
DELETE FROM "RefreshTokens" WHERE "ExpiresAtUtc" < NOW() - make_interval(days => $dataRetentionDays);
COMMIT;
"@

& psql "$psqlTarget" -v ON_ERROR_STOP=1 -c $deleteSql
Write-Host "`nRetention cleanup committed successfully."
