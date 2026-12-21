using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Settings → Payment methods: card and wallet switches. Existing tenants keep taking both (true).
    /// </summary>
    public partial class PaymentMethodSwitches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CardEnabled",
                table: "PosSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "WalletEnabled",
                table: "PosSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CardEnabled",
                table: "PosSettings");

            migrationBuilder.DropColumn(
                name: "WalletEnabled",
                table: "PosSettings");
        }
    }
}
