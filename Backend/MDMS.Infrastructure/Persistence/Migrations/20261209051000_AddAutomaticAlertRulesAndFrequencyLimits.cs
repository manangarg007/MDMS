using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MDMS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209051000_AddAutomaticAlertRulesAndFrequencyLimits")]
public sealed class AddAutomaticAlertRulesAndFrequencyLimits : Migration
{
    private const string IndexName = "IX_Alerts_MeterId_RuleType_Open";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>("Value", "Alerts", "numeric", nullable: true);
        migrationBuilder.AddColumn<int>("AbnormalFrequencyMinReadings", "ZoneSettings", "integer", nullable: false, defaultValue: 1);
        migrationBuilder.AddColumn<int>("AbnormalFrequencyMaxReadings", "ZoneSettings", "integer", nullable: false, defaultValue: 100);
        migrationBuilder.Sql("""
            ALTER TABLE "ZoneSettings"
                ALTER COLUMN "AbnormalFrequencyMinReadings" DROP DEFAULT,
                ALTER COLUMN "AbnormalFrequencyMaxReadings" DROP DEFAULT;
            UPDATE "Alerts" SET "Value" = "ConsumptionValue" WHERE "ConsumptionValue" IS NOT NULL;
            UPDATE "Alerts"
            SET "Status" = 'Open', "UpdatedAtUtc" = CURRENT_TIMESTAMP, "ConcurrencyToken" = gen_random_uuid()
            WHERE "RuleType" IS NOT NULL AND "Status" = 'Pending';
            """);
        ReplaceIndex(migrationBuilder, "Acknowledged");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ReplaceIndex(migrationBuilder, "Pending");
        migrationBuilder.DropColumn("Value", "Alerts");
        migrationBuilder.DropColumn("AbnormalFrequencyMinReadings", "ZoneSettings");
        migrationBuilder.DropColumn("AbnormalFrequencyMaxReadings", "ZoneSettings");
    }

    private static void ReplaceIndex(MigrationBuilder migrationBuilder, string additionalStatus)
    {
        migrationBuilder.DropIndex(IndexName, "Alerts");
        // Keep one active record and preserve any duplicates as resolved history.
        migrationBuilder.Sql($"""
            WITH ranked AS (
                SELECT "Id", row_number() OVER (
                    PARTITION BY "MeterId", "RuleType"
                    ORDER BY CASE WHEN "Status" = 'Acknowledged' THEN 0 ELSE 1 END,
                             "CreatedAtUtc" DESC, "Id"
                ) AS position
                FROM "Alerts"
                WHERE "MeterId" IS NOT NULL AND "RuleType" IS NOT NULL
                  AND "Status" IN ('Open', '{additionalStatus}')
            )
            UPDATE "Alerts" AS alert
            SET "Status" = 'Resolved', "ResolvedAtUtc" = COALESCE(alert."ResolvedAtUtc", CURRENT_TIMESTAMP),
                "UpdatedAtUtc" = CURRENT_TIMESTAMP, "ConcurrencyToken" = gen_random_uuid()
            FROM ranked
            WHERE alert."Id" = ranked."Id" AND ranked.position > 1;
            """);
        migrationBuilder.CreateIndex(IndexName, "Alerts", new[] { "MeterId", "RuleType" }, unique: true,
            filter: $"\"MeterId\" IS NOT NULL AND \"RuleType\" IS NOT NULL AND \"Status\" IN ('Open', '{additionalStatus}')");
    }
}
