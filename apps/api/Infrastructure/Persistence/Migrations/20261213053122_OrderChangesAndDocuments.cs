using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrderChangesAndDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "order_change_requests",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uuid", nullable: false),
                    Field = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OriginalValue = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ProposedValue = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_change_requests", x => x.Id);
                    table.CheckConstraint("ck_order_change_field", "\"Field\" IN ('clientReference','pickupAddress','deliveryAddress')");
                    table.CheckConstraint("ck_order_change_state", "\"State\" IN ('pending','needs_info','approved','rejected','withdrawn')");
                    table.CheckConstraint("ck_order_change_version", "\"Version\" BETWEEN 1 AND 24");
                    table.ForeignKey(
                        name: "FK_order_change_requests_identity_users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_change_requests_transport_orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "tf",
                        principalTable: "transport_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_documents",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    UploadedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Category = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    Visibility = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SizeBytes = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_documents", x => x.Id);
                    table.CheckConstraint("ck_order_document_category", "\"Category\" IN ('guide','proof','photo','receipt')");
                    table.CheckConstraint("ck_order_document_size", "\"SizeBytes\" BETWEEN 5 AND 4194304");
                    table.CheckConstraint("ck_order_document_state", "\"State\" IN ('uploading','quarantined','available','rejected','archived','failed')");
                    table.CheckConstraint("ck_order_document_type", "\"ContentType\" IN ('application/pdf','image/jpeg','image/png')");
                    table.CheckConstraint("ck_order_document_visibility", "\"Visibility\" IN ('client','internal')");
                    table.ForeignKey(
                        name: "FK_order_documents_identity_users_UploadedBy",
                        column: x => x.UploadedBy,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_documents_transport_orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "tf",
                        principalTable: "transport_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_change_events",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    Message = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_change_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_order_change_events_identity_users_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_change_events_order_change_requests_ChangeId",
                        column: x => x.ChangeId,
                        principalSchema: "tf",
                        principalTable: "order_change_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_order_change_events_ActorId",
                schema: "tf",
                table: "order_change_events",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_order_change_events_ChangeId_Version",
                schema: "tf",
                table: "order_change_events",
                columns: new[] { "ChangeId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_change_requests_OrderId_Field",
                schema: "tf",
                table: "order_change_requests",
                columns: new[] { "OrderId", "Field" },
                unique: true,
                filter: "\"State\" IN ('pending','needs_info')");

            migrationBuilder.CreateIndex(
                name: "IX_order_change_requests_OrderId_RequestedBy_RequestKey",
                schema: "tf",
                table: "order_change_requests",
                columns: new[] { "OrderId", "RequestedBy", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_change_requests_OrderId_UpdatedAt_Id",
                schema: "tf",
                table: "order_change_requests",
                columns: new[] { "OrderId", "UpdatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_order_change_requests_RequestedBy",
                schema: "tf",
                table: "order_change_requests",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_order_documents_client_visible",
                schema: "tf",
                table: "order_documents",
                columns: new[] { "OrderId", "CreatedAt", "Id" },
                filter: "\"State\" = 'available' AND \"Visibility\" = 'client'");

            migrationBuilder.CreateIndex(
                name: "IX_order_documents_OrderId_CreatedAt_Id",
                schema: "tf",
                table: "order_documents",
                columns: new[] { "OrderId", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_order_documents_UploadedBy",
                schema: "tf",
                table: "order_documents",
                column: "UploadedBy");
            migrationBuilder.Sql("""
                CREATE TRIGGER order_change_events_append_only BEFORE UPDATE OR DELETE ON tf.order_change_events
                  FOR EACH ROW EXECUTE FUNCTION tf.reject_audit_mutation();
                CREATE TRIGGER order_change_events_no_truncate BEFORE TRUNCATE ON tf.order_change_events
                  FOR EACH STATEMENT EXECUTE FUNCTION tf.reject_audit_mutation();
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_change_events",
                schema: "tf");

            migrationBuilder.DropTable(
                name: "order_documents",
                schema: "tf");

            migrationBuilder.DropTable(
                name: "order_change_requests",
                schema: "tf");
        }
    }
}
