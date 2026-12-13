using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ResendRecoveryDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeliveryAfter",
                schema: "tf",
                table: "password_recoveries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeliveryAttempts",
                schema: "tf",
                table: "password_recoveries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "DeliveryId",
                schema: "tf",
                table: "password_recoveries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProtectedDelivery",
                schema: "tf",
                table: "password_recoveries",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_password_recoveries_DeliveryAfter",
                schema: "tf",
                table: "password_recoveries",
                column: "DeliveryAfter",
                filter: "\"DeliveryId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_password_recoveries_DeliveryAfter",
                schema: "tf",
                table: "password_recoveries");

            migrationBuilder.DropColumn(
                name: "DeliveryAfter",
                schema: "tf",
                table: "password_recoveries");

            migrationBuilder.DropColumn(
                name: "DeliveryAttempts",
                schema: "tf",
                table: "password_recoveries");

            migrationBuilder.DropColumn(
                name: "DeliveryId",
                schema: "tf",
                table: "password_recoveries");

            migrationBuilder.DropColumn(
                name: "ProtectedDelivery",
                schema: "tf",
                table: "password_recoveries");
        }
    }
}
