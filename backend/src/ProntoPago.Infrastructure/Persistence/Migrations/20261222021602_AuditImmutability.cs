using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProntoPago.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditImmutability : Migration
    {
        // SQL crudo justificado (ADR-019, coding-standards): EF Core no expresa triggers. RN-20 exige que audit_log no se edite ni se borre.
        // shortcut: un solo rol de base de datos; separar rol de migración y de ejecución con REVOKE al endurecer producción.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION audit_log_immutable() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                  RAISE EXCEPTION 'audit_log es inmutable';
                END;
                $$;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER trg_audit_log_no_change BEFORE UPDATE OR DELETE ON audit_log
                FOR EACH ROW EXECUTE FUNCTION audit_log_immutable();
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER trg_audit_log_no_truncate BEFORE TRUNCATE ON audit_log
                FOR EACH STATEMENT EXECUTE FUNCTION audit_log_immutable();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_audit_log_no_truncate ON audit_log;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_audit_log_no_change ON audit_log;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS audit_log_immutable();");
        }
    }
}
