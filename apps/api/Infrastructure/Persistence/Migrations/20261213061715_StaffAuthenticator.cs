using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffAuthenticator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "staff_authenticators",
                schema: "tf",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProtectedKey = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    EnrollmentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    EnrollmentExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ChallengeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SetupChallengeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ChallengeExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastUsedStep = table.Column<long>(type: "bigint", nullable: true),
                    RecoveryHashes = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_authenticators", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_staff_authenticators_identity_users_UserId",
                        column: x => x.UserId,
                        principalSchema: "tf",
                        principalTable: "identity_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "staff_authenticators",
                schema: "tf");
        }
    }
}
