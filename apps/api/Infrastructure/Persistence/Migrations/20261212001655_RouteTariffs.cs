using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RouteTariffs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "route_tariffs",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Origin = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Destination = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    VehicleTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    Conditions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_route_tariffs", x => x.Id);
                    table.CheckConstraint("ck_tariff_amount", "\"Amount\" > 0");
                    table.CheckConstraint("ck_tariff_currency", "\"Currency\" IN ('PEN','USD')");
                    table.CheckConstraint("ck_tariff_window", "\"ValidFrom\" <= \"ValidUntil\"");
                    table.ForeignKey(
                        name: "FK_route_tariffs_vehicle_types_VehicleTypeId",
                        column: x => x.VehicleTypeId,
                        principalSchema: "tf",
                        principalTable: "vehicle_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_route_tariffs_Origin_Destination_VehicleTypeId_Currency",
                schema: "tf",
                table: "route_tariffs",
                columns: new[] { "Origin", "Destination", "VehicleTypeId", "Currency" },
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_route_tariffs_VehicleTypeId",
                schema: "tf",
                table: "route_tariffs",
                column: "VehicleTypeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "route_tariffs",
                schema: "tf");
        }
    }
}
