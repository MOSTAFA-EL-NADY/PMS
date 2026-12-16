using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPointsRedemption : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PointsRefundValue",
                table: "Returns",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "PointsRefunded",
                table: "Returns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "PointValue",
                table: "Payments",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Points",
                table: "Payments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinRedeemPoints",
                table: "LoyaltySettings",
                type: "integer",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.AddColumn<decimal>(
                name: "PointValue",
                table: "LoyaltySettings",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0.10m);

            migrationBuilder.AddColumn<bool>(
                name: "RedemptionEnabled",
                table: "LoyaltySettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Returns_PointsRefund",
                table: "Returns",
                sql: "\"PointsRefunded\" >= 0 AND \"PointsRefundValue\" >= 0 AND \"PointsRefundValue\" <= \"RefundTotal\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Points",
                table: "Payments",
                sql: "(\"Points\" IS NULL) = (\"PointValue\" IS NULL) AND (\"Points\" IS NULL OR \"Points\" > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LoyaltySettings_Redemption",
                table: "LoyaltySettings",
                sql: "\"PointValue\" > 0 AND \"MinRedeemPoints\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Returns_PointsRefund",
                table: "Returns");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Points",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_LoyaltySettings_Redemption",
                table: "LoyaltySettings");

            migrationBuilder.DropColumn(
                name: "PointsRefundValue",
                table: "Returns");

            migrationBuilder.DropColumn(
                name: "PointsRefunded",
                table: "Returns");

            migrationBuilder.DropColumn(
                name: "PointValue",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Points",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "MinRedeemPoints",
                table: "LoyaltySettings");

            migrationBuilder.DropColumn(
                name: "PointValue",
                table: "LoyaltySettings");

            migrationBuilder.DropColumn(
                name: "RedemptionEnabled",
                table: "LoyaltySettings");
        }
    }
}
