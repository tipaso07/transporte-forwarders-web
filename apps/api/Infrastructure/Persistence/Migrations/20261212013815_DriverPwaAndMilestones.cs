using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DriverPwaAndMilestones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO tf.identity_roles ("Id","Name","NormalizedName","ConcurrencyStamp")
                SELECT gen_random_uuid(),'Driver','DRIVER',gen_random_uuid()::text
                WHERE NOT EXISTS (SELECT 1 FROM tf.identity_roles WHERE "NormalizedName"='DRIVER');

                """);
            migrationBuilder.AddColumn<Guid>(
                name: "DriverId",
                schema: "tf",
                table: "transport_orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "driver_accounts",
                schema: "tf",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_driver_accounts", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_driver_accounts_identity_users_UserId",
                        column: x => x.UserId,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "driver_invitations",
                schema: "tf",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    InvitedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_driver_invitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_driver_invitations_identity_users_InvitedBy",
                        column: x => x.InvitedBy,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_transport_orders_DriverId_State_PickupDate",
                schema: "tf",
                table: "transport_orders",
                columns: new[] { "DriverId", "State", "PickupDate" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_order_state",
                schema: "tf",
                table: "transport_orders",
                sql: "\"State\" IN ('request_registered','service_confirmed','pickup_scheduled','unit_assigned','cargo_picked_up','in_transit','at_destination','delivered','cancelled')");

            migrationBuilder.CreateIndex(
                name: "IX_driver_invitations_InvitedBy",
                schema: "tf",
                table: "driver_invitations",
                column: "InvitedBy");

            migrationBuilder.CreateIndex(
                name: "IX_driver_invitations_NormalizedEmail",
                schema: "tf",
                table: "driver_invitations",
                column: "NormalizedEmail",
                unique: true,
                filter: "\"AcceptedAt\" IS NULL AND \"RevokedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_driver_invitations_TokenHash",
                schema: "tf",
                table: "driver_invitations",
                column: "TokenHash",
                unique: true);

            migrationBuilder.Sql("REVOKE ALL ON tf.driver_accounts, tf.driver_invitations FROM PUBLIC;");
            migrationBuilder.AddForeignKey(
                name: "FK_transport_orders_driver_accounts_DriverId",
                schema: "tf",
                table: "transport_orders",
                column: "DriverId",
                principalSchema: "tf",
                principalTable: "driver_accounts",
                principalColumn: "UserId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_transport_orders_driver_accounts_DriverId",
                schema: "tf",
                table: "transport_orders");

            migrationBuilder.DropTable(
                name: "driver_accounts",
                schema: "tf");

            migrationBuilder.DropTable(
                name: "driver_invitations",
                schema: "tf");

            migrationBuilder.DropIndex(
                name: "IX_transport_orders_DriverId_State_PickupDate",
                schema: "tf",
                table: "transport_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_order_state",
                schema: "tf",
                table: "transport_orders");

            migrationBuilder.DropColumn(
                name: "DriverId",
                schema: "tf",
                table: "transport_orders");
        }
    }
}
