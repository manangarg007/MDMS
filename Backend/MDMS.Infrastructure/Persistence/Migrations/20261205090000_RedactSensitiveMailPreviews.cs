using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MDMS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261205090000_RedactSensitiveMailPreviews")]
public sealed class RedactSensitiveMailPreviews : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            UPDATE "MailMessages"
            SET "Body" = 'Sensitive content was redacted from this preview.',
                "ResetUrl" = NULL
            WHERE "Type" IN ('credentials', 'password-reset', 'account-setup')
               OR "ResetUrl" IS NOT NULL;
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Redacted content cannot be recovered.
    }
}
