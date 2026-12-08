using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MDMS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209000000_BackfillBillTariffRates")]
public partial class BackfillBillTariffRates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Older seeded bills predate TariffRatePerKwh. Their amount is the rounded
        // sum of daily consumption multiplied by one fixed rate, so the rounded
        // amount/units ratio restores the rate shown on the bill.
        migrationBuilder.Sql("""
            UPDATE "Bills"
            SET "TariffRatePerKwh" = ROUND("Amount" / NULLIF("Units", 0), 2)
            WHERE "TariffRatePerKwh" <= 0 AND "Units" > 0;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
