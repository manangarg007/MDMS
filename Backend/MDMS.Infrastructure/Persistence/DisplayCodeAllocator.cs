using System.Globalization;
using System.Numerics;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Persistence;

internal static class DisplayCodeAllocator
{
    // Use one transaction-scoped lock because a creation can also create an
    // account and audit entries in the same transaction.
    private const long AllocationLock = 0x4D444D53434F4445;

    public static async Task<IReadOnlyList<string>> AllocateAsync(
        ApplicationDbContext db, string prefix, int minimumDigits, int count, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Display code allocation requires a write transaction.");

        var table = prefix switch
        {
            "U" or "ZA" or "E" => "Users",
            "M" => "Meters",
            "Z" => "Zones",
            "B" => "Bills",
            "N" => "Notifications",
            "LOG" => "AuditLogs",
            _ => throw new ArgumentException("Unknown display code prefix.", nameof(prefix))
        };

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({AllocationLock})", cancellationToken);

        var highestCode = await db.Database.SqlQueryRaw<string>(
            """SELECT COALESCE(MAX(SUBSTRING("Code" FROM {0})::numeric), 0)::text AS "Value" FROM """ +
            "\"" + table + "\"" + """ WHERE "Code" ~ {1}""",
            prefix.Length + 1, $"^{prefix}[0-9]+$").SingleAsync(cancellationToken);
        var highest = BigInteger.Parse(highestCode, CultureInfo.InvariantCulture);
        var codes = Enumerable.Range(1, count)
            .Select(offset => prefix + (highest + offset).ToString($"D{minimumDigits}", CultureInfo.InvariantCulture))
            .ToArray();

        if (codes.Any(code => code.Length > 32))
            throw new InvalidOperationException($"No display codes remain in the '{prefix}' series.");

        return codes;
    }
}
