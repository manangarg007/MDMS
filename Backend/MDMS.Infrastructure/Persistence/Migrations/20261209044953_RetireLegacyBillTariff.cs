using Microsoft.EntityFrameworkCore.Migrations;

namespace MDMS.Infrastructure.Persistence.Migrations;

public partial class RetireLegacyBillTariff : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Retire the EF mapping while preserving historical rates and links in PostgreSQL.
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Earlier versions can still read the original columns and table.
    }
}
