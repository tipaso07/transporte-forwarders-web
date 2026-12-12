using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SpotQuoteOpportunities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SpotOpportunityId",
                schema: "tf",
                table: "quote_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "spot_opportunities",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Destination = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AvailableFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    AvailableUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpiresOn = table.Column<DateOnly>(type: "date", nullable: false),
                    MaxWeightKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    MaxVolumeM3 = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PublishedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_spot_opportunities", x => x.Id);
                    table.CheckConstraint("ck_spot_capacity", "\"MaxWeightKg\" > 0 AND \"MaxVolumeM3\" > 0");
                    table.CheckConstraint("ck_spot_state", "\"State\" IN ('published','withdrawn','used')");
                    table.CheckConstraint("ck_spot_window", "\"AvailableFrom\" <= \"AvailableUntil\" AND \"ExpiresOn\" <= \"AvailableUntil\"");
                    table.ForeignKey(
                        name: "FK_spot_opportunities_identity_users_PublishedBy",
                        column: x => x.PublishedBy,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_spot_opportunities_transport_orders_SourceOrderId",
                        column: x => x.SourceOrderId,
                        principalSchema: "tf",
                        principalTable: "transport_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_quote_requests_SpotOpportunityId",
                schema: "tf",
                table: "quote_requests",
                column: "SpotOpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_spot_opportunities_Destination_ExpiresOn_AvailableFrom",
                schema: "tf",
                table: "spot_opportunities",
                columns: new[] { "Destination", "ExpiresOn", "AvailableFrom" },
                filter: "\"State\" = 'published'");

            migrationBuilder.CreateIndex(
                name: "IX_spot_opportunities_PublishedBy",
                schema: "tf",
                table: "spot_opportunities",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_spot_opportunities_SourceOrderId",
                schema: "tf",
                table: "spot_opportunities",
                column: "SourceOrderId",
                unique: true,
                filter: "\"State\" = 'used'");

            migrationBuilder.CreateIndex(
                name: "IX_spot_opportunities_SourceOrderId_State",
                schema: "tf",
                table: "spot_opportunities",
                columns: new[] { "SourceOrderId", "State" });

            migrationBuilder.AddForeignKey(
                name: "FK_quote_requests_spot_opportunities_SpotOpportunityId",
                schema: "tf",
                table: "quote_requests",
                column: "SpotOpportunityId",
                principalSchema: "tf",
                principalTable: "spot_opportunities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_quote_requests_spot_opportunities_SpotOpportunityId",
                schema: "tf",
                table: "quote_requests");

            migrationBuilder.DropTable(
                name: "spot_opportunities",
                schema: "tf");

            migrationBuilder.DropIndex(
                name: "IX_quote_requests_SpotOpportunityId",
                schema: "tf",
                table: "quote_requests");

            migrationBuilder.DropColumn(
                name: "SpotOpportunityId",
                schema: "tf",
                table: "quote_requests");
        }
    }
}
