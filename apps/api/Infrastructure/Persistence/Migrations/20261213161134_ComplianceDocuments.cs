using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ComplianceDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "compliance_documents",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: true),
                    DriverId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    DocumentNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    LicenseCategory = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ExpiresOn = table.Column<DateOnly>(type: "date", nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compliance_documents", x => x.Id);
                    table.CheckConstraint("ck_compliance_document_subject", "(\"Kind\" IN ('soat', 'inspection') AND \"VehicleId\" IS NOT NULL AND \"DriverId\" IS NULL AND \"LicenseCategory\" IS NULL) OR (\"Kind\" = 'license' AND \"DriverId\" IS NOT NULL AND \"VehicleId\" IS NULL AND \"LicenseCategory\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_compliance_documents_driver_accounts_DriverId",
                        column: x => x.DriverId,
                        principalSchema: "tf",
                        principalTable: "driver_accounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_compliance_documents_identity_users_RecordedBy",
                        column: x => x.RecordedBy,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_compliance_documents_vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalSchema: "tf",
                        principalTable: "vehicles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_compliance_documents_DriverId_Kind",
                schema: "tf",
                table: "compliance_documents",
                columns: new[] { "DriverId", "Kind" },
                unique: true,
                filter: " \"IsCurrent\" AND \"DriverId\" IS NOT NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_compliance_documents_RecordedBy",
                schema: "tf",
                table: "compliance_documents",
                column: "RecordedBy");

            migrationBuilder.CreateIndex(
                name: "IX_compliance_documents_VehicleId_Kind",
                schema: "tf",
                table: "compliance_documents",
                columns: new[] { "VehicleId", "Kind" },
                unique: true,
                filter: " \"IsCurrent\" AND \"VehicleId\" IS NOT NULL ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "compliance_documents",
                schema: "tf");
        }
    }
}
