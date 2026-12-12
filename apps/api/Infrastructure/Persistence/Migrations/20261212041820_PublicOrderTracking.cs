using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublicOrderTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_workflow_events_OrderId",
                schema: "tf",
                table: "workflow_events");

            migrationBuilder.CreateTable(
                name: "order_tracking_credentials",
                schema: "tf",
                columns: table => new
                {
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    SecretHash = table.Column<byte[]>(type: "bytea", nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_tracking_credentials", x => x.OrderId);
                    table.CheckConstraint("ck_order_tracking_credential", "octet_length(\"SecretHash\") = 32 AND \"ExpiresAt\" > \"IssuedAt\" AND \"Version\" > 0");
                    table.ForeignKey(
                        name: "FK_order_tracking_credentials_transport_orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "tf",
                        principalTable: "transport_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_workflow_events_OrderId_Action_OccurredAt",
                schema: "tf",
                table: "workflow_events",
                columns: new[] { "OrderId", "Action", "OccurredAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_tracking_credentials",
                schema: "tf");

            migrationBuilder.DropIndex(
                name: "IX_workflow_events_OrderId_Action_OccurredAt",
                schema: "tf",
                table: "workflow_events");

            migrationBuilder.CreateIndex(
                name: "IX_workflow_events_OrderId",
                schema: "tf",
                table: "workflow_events",
                column: "OrderId");
        }
    }
}
