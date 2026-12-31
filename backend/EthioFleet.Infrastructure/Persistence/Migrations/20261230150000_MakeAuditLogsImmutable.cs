using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace EthioFleet.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261230150000_MakeAuditLogsImmutable")]
    public partial class MakeAuditLogsImmutable : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION prevent_audit_log_mutation()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $function$
                BEGIN
                    RAISE EXCEPTION 'Audit logs are immutable';
                END;
                $function$;

                CREATE TRIGGER audit_logs_immutable_before_update
                BEFORE UPDATE ON audit_logs
                FOR EACH ROW EXECUTE FUNCTION prevent_audit_log_mutation();

                CREATE TRIGGER audit_logs_immutable_before_delete
                BEFORE DELETE ON audit_logs
                FOR EACH ROW EXECUTE FUNCTION prevent_audit_log_mutation();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS audit_logs_immutable_before_update ON audit_logs;
                DROP TRIGGER IF EXISTS audit_logs_immutable_before_delete ON audit_logs;
                DROP FUNCTION IF EXISTS prevent_audit_log_mutation();
                """);
        }
    }
}
