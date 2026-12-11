using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FleetRegistry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "vehicle_types",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MaxWeightKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    MaxVolumeM3 = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vehicle_types", x => x.Id);
                    table.CheckConstraint("ck_vehicle_type_capacity", "\"MaxWeightKg\" > 0 AND \"MaxVolumeM3\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "vehicles",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Plate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    RegisteredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vehicles", x => x.Id);
                    table.CheckConstraint("ck_vehicle_state", "\"State\" IN ('available','assigned','maintenance','inactive')");
                    table.ForeignKey(
                        name: "FK_vehicles_vehicle_types_TypeId",
                        column: x => x.TypeId,
                        principalSchema: "tf",
                        principalTable: "vehicle_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_blocks",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vehicle_blocks", x => x.Id);
                    table.CheckConstraint("ck_block_kind", "\"Kind\" IN ('service','maintenance','reservation')");
                    table.CheckConstraint("ck_block_window", "\"StartsAt\" < \"EndsAt\"");
                    table.ForeignKey(
                        name: "FK_vehicle_blocks_vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalSchema: "tf",
                        principalTable: "vehicles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_blocks_VehicleId_StartsAt_EndsAt",
                schema: "tf",
                table: "vehicle_blocks",
                columns: new[] { "VehicleId", "StartsAt", "EndsAt" },
                filter: "\"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_types_Name",
                schema: "tf",
                table: "vehicle_types",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vehicles_IsActive_State_TypeId",
                schema: "tf",
                table: "vehicles",
                columns: new[] { "IsActive", "State", "TypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_vehicles_Plate",
                schema: "tf",
                table: "vehicles",
                column: "Plate",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vehicles_TypeId",
                schema: "tf",
                table: "vehicles",
                column: "TypeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vehicle_blocks",
                schema: "tf");

            migrationBuilder.DropTable(
                name: "vehicles",
                schema: "tf");

            migrationBuilder.DropTable(
                name: "vehicle_types",
                schema: "tf");
        }
    }
}
