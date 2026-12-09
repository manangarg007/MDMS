using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MDMS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209050000_EnsureMeterReadingTimestampIndex")]
public sealed class EnsureMeterReadingTimestampIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_MeterReadings_MeterId_ReadingTimestampUtc"
            ON "MeterReadings" ("MeterId", "ReadingTimestampUtc");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // InitialCreate owns the index and it must remain present at the previous migration.
    }
}
