using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QuoteWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "order_code_seq",
                schema: "tf");

            migrationBuilder.CreateTable(
                name: "quote_requests",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Origin = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Destination = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PickupDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DeliveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    WeightKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    VolumeM3 = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ClientReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TariffId = table.Column<Guid>(type: "uuid", nullable: true),
                    VehicleTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    Conditions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    OfferValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ReviewNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quote_requests", x => x.Id);
                    table.CheckConstraint("ck_quote_amount", "\"Amount\" IS NULL OR \"Amount\" > 0");
                    table.CheckConstraint("ck_quote_capacity", "\"WeightKg\" > 0 AND \"VolumeM3\" > 0");
                    table.CheckConstraint("ck_quote_currency", "\"Currency\" IS NULL OR \"Currency\" IN ('PEN','USD')");
                    table.CheckConstraint("ck_quote_state", "\"State\" IN ('pending','approved','accepted','rejected','converted')");
                    table.CheckConstraint("ck_quote_window", "\"PickupDate\" <= \"DeliveryDate\"");
                    table.ForeignKey(
                        name: "FK_quote_requests_companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "tf",
                        principalTable: "companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quote_requests_identity_users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quote_requests_route_tariffs_TariffId",
                        column: x => x.TariffId,
                        principalSchema: "tf",
                        principalTable: "route_tariffs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quote_requests_vehicle_types_VehicleTypeId",
                        column: x => x.VehicleTypeId,
                        principalSchema: "tf",
                        principalTable: "vehicle_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transport_orders",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('tf.order_code_seq')"),
                    QuoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleBlockId = table.Column<Guid>(type: "uuid", nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Origin = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Destination = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PickupDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DeliveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    WeightKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    VolumeM3 = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Conditions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ClientReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PurchaseOrder = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    GuideReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Sender = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    PickupAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Recipient = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    DeliveryAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    PackagesCount = table.Column<int>(type: "integer", nullable: true),
                    State = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transport_orders", x => x.Id);
                    table.CheckConstraint("ck_order_amount_capacity", "\"Amount\" > 0 AND \"WeightKg\" > 0 AND \"VolumeM3\" > 0");
                    table.CheckConstraint("ck_order_packages", "\"PackagesCount\" IS NULL OR \"PackagesCount\" > 0");
                    table.CheckConstraint("ck_order_window", "\"PickupDate\" <= \"DeliveryDate\"");
                    table.ForeignKey(
                        name: "FK_transport_orders_companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "tf",
                        principalTable: "companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transport_orders_quote_requests_QuoteId",
                        column: x => x.QuoteId,
                        principalSchema: "tf",
                        principalTable: "quote_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transport_orders_vehicle_blocks_VehicleBlockId",
                        column: x => x.VehicleBlockId,
                        principalSchema: "tf",
                        principalTable: "vehicle_blocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transport_orders_vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalSchema: "tf",
                        principalTable: "vehicles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "workflow_events",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QuoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_workflow_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_workflow_events_identity_users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_workflow_events_quote_requests_QuoteId",
                        column: x => x.QuoteId,
                        principalSchema: "tf",
                        principalTable: "quote_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_workflow_events_transport_orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "tf",
                        principalTable: "transport_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_quote_requests_CompanyId_CreatedAt_Id",
                schema: "tf",
                table: "quote_requests",
                columns: new[] { "CompanyId", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_quote_requests_CreatedBy_ClientRequestId",
                schema: "tf",
                table: "quote_requests",
                columns: new[] { "CreatedBy", "ClientRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_quote_requests_State_CreatedAt",
                schema: "tf",
                table: "quote_requests",
                columns: new[] { "State", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_quote_requests_TariffId",
                schema: "tf",
                table: "quote_requests",
                column: "TariffId");

            migrationBuilder.CreateIndex(
                name: "IX_quote_requests_VehicleTypeId",
                schema: "tf",
                table: "quote_requests",
                column: "VehicleTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_transport_orders_CompanyId_CreatedAt_Id",
                schema: "tf",
                table: "transport_orders",
                columns: new[] { "CompanyId", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_transport_orders_Number",
                schema: "tf",
                table: "transport_orders",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transport_orders_QuoteId",
                schema: "tf",
                table: "transport_orders",
                column: "QuoteId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transport_orders_VehicleBlockId",
                schema: "tf",
                table: "transport_orders",
                column: "VehicleBlockId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transport_orders_VehicleId",
                schema: "tf",
                table: "transport_orders",
                column: "VehicleId");

            migrationBuilder.CreateIndex(
                name: "IX_workflow_events_ActorUserId",
                schema: "tf",
                table: "workflow_events",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_workflow_events_OrderId",
                schema: "tf",
                table: "workflow_events",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_workflow_events_QuoteId_OccurredAt",
                schema: "tf",
                table: "workflow_events",
                columns: new[] { "QuoteId", "OccurredAt" });
            migrationBuilder.Sql("""
                CREATE TRIGGER workflow_event_append_only BEFORE UPDATE OR DELETE ON tf.workflow_events
                  FOR EACH ROW EXECUTE FUNCTION tf.reject_audit_mutation();
                CREATE TRIGGER workflow_event_no_truncate BEFORE TRUNCATE ON tf.workflow_events
                  FOR EACH STATEMENT EXECUTE FUNCTION tf.reject_audit_mutation();
                REVOKE ALL ON tf.quote_requests, tf.transport_orders, tf.workflow_events FROM PUBLIC;
                REVOKE ALL ON SEQUENCE tf.order_code_seq FROM PUBLIC;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "workflow_events",
                schema: "tf");

            migrationBuilder.DropTable(
                name: "transport_orders",
                schema: "tf");

            migrationBuilder.DropTable(
                name: "quote_requests",
                schema: "tf");

            migrationBuilder.DropSequence(
                name: "order_code_seq",
                schema: "tf");
        }
    }
}
