using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MDMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRazorpayPaymentOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_BillId",
                table: "PaymentTransactions");

            migrationBuilder.AddColumn<string>(
                name: "GatewayOrderId",
                table: "PaymentTransactions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GatewayPaymentId",
                table: "PaymentTransactions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_BillId_Succeeded",
                table: "PaymentTransactions",
                column: "BillId",
                unique: true,
                filter: "\"Status\" = 'Succeeded'");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_BillId_Pending",
                table: "PaymentTransactions",
                column: "BillId",
                unique: true,
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_GatewayOrderId",
                table: "PaymentTransactions",
                column: "GatewayOrderId",
                unique: true,
                filter: "\"GatewayOrderId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_GatewayPaymentId",
                table: "PaymentTransactions",
                column: "GatewayPaymentId",
                unique: true,
                filter: "\"GatewayPaymentId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_BillId_Pending",
                table: "PaymentTransactions");

            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_BillId_Succeeded",
                table: "PaymentTransactions");

            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_GatewayOrderId",
                table: "PaymentTransactions");

            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_GatewayPaymentId",
                table: "PaymentTransactions");

            migrationBuilder.DropColumn(
                name: "GatewayOrderId",
                table: "PaymentTransactions");

            migrationBuilder.DropColumn(
                name: "GatewayPaymentId",
                table: "PaymentTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_BillId",
                table: "PaymentTransactions",
                column: "BillId",
                unique: true,
                filter: "\"Status\" = 'Succeeded'");
        }
    }
}
