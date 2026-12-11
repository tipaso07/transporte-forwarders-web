using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransporteForwarders.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenPrivateSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                REVOKE ALL ON SCHEMA tf FROM PUBLIC;
                REVOKE ALL ON ALL TABLES IN SCHEMA tf FROM PUBLIC;
                REVOKE ALL ON ALL SEQUENCES IN SCHEMA tf FROM PUBLIC;
                ALTER DEFAULT PRIVILEGES IN SCHEMA tf REVOKE ALL ON TABLES FROM PUBLIC;
                ALTER DEFAULT PRIVILEGES IN SCHEMA tf REVOKE ALL ON SEQUENCES FROM PUBLIC;
                DO $tf$
                DECLARE role_name text;
                BEGIN
                  FOREACH role_name IN ARRAY ARRAY['anon','authenticated'] LOOP
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = role_name) THEN
                      EXECUTE format('REVOKE ALL ON SCHEMA tf FROM %I', role_name);
                      EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA tf FROM %I', role_name);
                      EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA tf FROM %I', role_name);
                      EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA tf REVOKE ALL ON TABLES FROM %I', role_name);
                      EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA tf REVOKE ALL ON SEQUENCES FROM %I', role_name);
                    END IF;
                  END LOOP;
                END $tf$;
                CREATE FUNCTION tf.reject_audit_mutation() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $tf$
                BEGIN
                  RAISE EXCEPTION 'Audit events are append-only';
                END $tf$;
                REVOKE ALL ON FUNCTION tf.reject_audit_mutation() FROM PUBLIC;
                CREATE TRIGGER audit_append_only
                  BEFORE UPDATE OR DELETE ON tf.audit_events
                  FOR EACH ROW EXECUTE FUNCTION tf.reject_audit_mutation();
                CREATE TRIGGER audit_no_truncate
                  BEFORE TRUNCATE ON tf.audit_events
                  FOR EACH STATEMENT EXECUTE FUNCTION tf.reject_audit_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS audit_no_truncate ON tf.audit_events;
                DROP TRIGGER IF EXISTS audit_append_only ON tf.audit_events;
                DROP FUNCTION IF EXISTS tf.reject_audit_mutation();
                """);
            // Deliberately do not restore public or anon grants.
        }
    }
}
