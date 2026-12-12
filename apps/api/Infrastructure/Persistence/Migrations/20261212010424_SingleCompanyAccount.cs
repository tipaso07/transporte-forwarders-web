using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SingleCompanyAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_membership_role",
                schema: "tf",
                table: "company_memberships");

            migrationBuilder.DropCheckConstraint(
                name: "ck_invitation_role",
                schema: "tf",
                table: "company_invitations");

            // Never choose a real company's account automatically. Resolve duplicates deliberately before migration.
            migrationBuilder.Sql("""
                DO $tf$ BEGIN
                  IF EXISTS (SELECT 1 FROM tf.company_memberships WHERE "IsActive" GROUP BY "CompanyId" HAVING count(*) > 1)
                     OR EXISTS (SELECT 1 FROM tf.company_memberships WHERE "IsActive" GROUP BY "UserId" HAVING count(*) > 1) THEN
                    RAISE EXCEPTION 'Resolve duplicate active company accounts before applying SingleCompanyAccount';
                  END IF;
                END $tf$;
                INSERT INTO tf.audit_events ("Id","CompanyId","Action","ResourceId","OccurredAt")
                SELECT gen_random_uuid(),"CompanyId",'membership.role.normalized',"UserId",now()
                FROM tf.company_memberships WHERE "Role" = 'CustomerAdministrator';
                UPDATE tf.company_memberships SET "Role"='Customer' WHERE "Role"='CustomerAdministrator';
                INSERT INTO tf.audit_events ("Id","CompanyId","Action","ResourceId","OccurredAt")
                SELECT gen_random_uuid(),"CompanyId",'membership.invitation.revoked',"Id",now()
                FROM tf.company_invitations WHERE "AcceptedAt" IS NULL AND "RevokedAt" IS NULL;
                UPDATE tf.company_invitations SET "RevokedAt"=now() WHERE "AcceptedAt" IS NULL AND "RevokedAt" IS NULL;
                UPDATE tf.company_invitations SET "Role"='Customer' WHERE "Role"='CustomerAdministrator';
                """);
            migrationBuilder.CreateIndex(
                name: "IX_company_memberships_CompanyId",
                schema: "tf",
                table: "company_memberships",
                column: "CompanyId",
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_company_memberships_UserId",
                schema: "tf",
                table: "company_memberships",
                column: "UserId",
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.AddCheckConstraint(
                name: "ck_membership_role",
                schema: "tf",
                table: "company_memberships",
                sql: "\"Role\" = 'Customer'");

            migrationBuilder.CreateIndex(
                name: "IX_company_invitations_CompanyId",
                schema: "tf",
                table: "company_invitations",
                column: "CompanyId",
                unique: true,
                filter: "\"AcceptedAt\" IS NULL AND \"RevokedAt\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_invitation_role",
                schema: "tf",
                table: "company_invitations",
                sql: "\"Role\" = 'Customer'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_company_memberships_CompanyId",
                schema: "tf",
                table: "company_memberships");

            migrationBuilder.DropIndex(
                name: "IX_company_memberships_UserId",
                schema: "tf",
                table: "company_memberships");

            migrationBuilder.DropCheckConstraint(
                name: "ck_membership_role",
                schema: "tf",
                table: "company_memberships");

            migrationBuilder.DropIndex(
                name: "IX_company_invitations_CompanyId",
                schema: "tf",
                table: "company_invitations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_invitation_role",
                schema: "tf",
                table: "company_invitations");

            migrationBuilder.AddCheckConstraint(
                name: "ck_membership_role",
                schema: "tf",
                table: "company_memberships",
                sql: "\"Role\" IN ('Customer','CustomerAdministrator')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_invitation_role",
                schema: "tf",
                table: "company_invitations",
                sql: "\"Role\" IN ('Customer','CustomerAdministrator')");
        }
    }
}
