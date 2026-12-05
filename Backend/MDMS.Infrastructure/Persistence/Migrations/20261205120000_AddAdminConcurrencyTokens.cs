using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MDMS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261205120000_AddAdminConcurrencyTokens")]
public sealed class AddAdminConcurrencyTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ConcurrencyToken",
            table: "Zones",
            type: "uuid",
            nullable: false,
            defaultValue: Guid.Empty);

        migrationBuilder.AddColumn<Guid>(
            name: "ConcurrencyToken",
            table: "Meters",
            type: "uuid",
            nullable: false,
            defaultValue: Guid.Empty);

        migrationBuilder.AddColumn<Guid>(
            name: "ConcurrencyToken",
            table: "Users",
            type: "uuid",
            nullable: false,
            defaultValue: Guid.Empty);

        migrationBuilder.AddColumn<Guid>(
            name: "ConcurrencyToken",
            table: "Alerts",
            type: "uuid",
            nullable: false,
            defaultValue: Guid.Empty);

        migrationBuilder.AddColumn<Guid>(
            name: "ConcurrencyToken",
            table: "ZoneSettings",
            type: "uuid",
            nullable: false,
            defaultValue: Guid.Empty);

        migrationBuilder.AddColumn<Guid>(
            name: "ConcurrencyToken",
            table: "EnterpriseSettings",
            type: "uuid",
            nullable: false,
            defaultValue: Guid.Empty);

    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ConcurrencyToken", table: "Zones");
        migrationBuilder.DropColumn(name: "ConcurrencyToken", table: "Meters");
        migrationBuilder.DropColumn(name: "ConcurrencyToken", table: "Users");
        migrationBuilder.DropColumn(name: "ConcurrencyToken", table: "Alerts");
        migrationBuilder.DropColumn(name: "ConcurrencyToken", table: "ZoneSettings");
        migrationBuilder.DropColumn(name: "ConcurrencyToken", table: "EnterpriseSettings");
    }
}
