using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProntoPago.Infrastructure.Persistence.Migrations;

// shortcut: migración escrita en SQL (CHECK, índices y triggers que EF no genera) y sin snapshot del modelo.
// Cada migración nueva se escribe igual mientras no se adopte "dotnet ef migrations add".
[DbContext(typeof(AppDbContext))]
[Migration("20261221000001_Initial")]
public sealed class Initial : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            CREATE TABLE payers (
              id TEXT NOT NULL PRIMARY KEY,
              name TEXT NOT NULL,
              limit_cents INTEGER NOT NULL,
              reserved_cents INTEGER NOT NULL DEFAULT 0,
              used_cents INTEGER NOT NULL DEFAULT 0,
              CHECK (reserved_cents >= 0 AND used_cents >= 0 AND reserved_cents + used_cents <= limit_cents)
            );
            """);
        m.Sql("""
            CREATE TABLE suppliers (
              id TEXT NOT NULL PRIMARY KEY,
              payer_id TEXT NOT NULL REFERENCES payers(id),
              name TEXT NOT NULL,
              limit_cents INTEGER NULL,
              reserved_cents INTEGER NOT NULL DEFAULT 0,
              used_cents INTEGER NOT NULL DEFAULT 0,
              CHECK (reserved_cents >= 0 AND used_cents >= 0),
              CHECK (limit_cents IS NULL OR reserved_cents + used_cents <= limit_cents)
            );
            """);
        m.Sql("""
            CREATE TABLE users (
              id TEXT NOT NULL PRIMARY KEY,
              email TEXT NOT NULL UNIQUE,
              password_hash TEXT NOT NULL,
              role TEXT NOT NULL CHECK (role IN ('SUPPLIER', 'OPERATOR')),
              supplier_id TEXT NULL REFERENCES suppliers(id),
              CHECK ((role = 'SUPPLIER' AND supplier_id IS NOT NULL) OR (role = 'OPERATOR' AND supplier_id IS NULL))
            );
            """);
        // shortcut: negotiation_id sin clave foránea porque negotiations llega con BE-2; añadirla allí.
        m.Sql("""
            CREATE TABLE invoices (
              id TEXT NOT NULL PRIMARY KEY,
              supplier_id TEXT NOT NULL REFERENCES suppliers(id),
              amount_cents INTEGER NOT NULL CHECK (amount_cents > 0),
              due_date TEXT NOT NULL,
              status TEXT NOT NULL CHECK (status IN ('AVAILABLE', 'RESERVED', 'NEGOTIATED', 'BLOCKED')),
              negotiation_id TEXT NULL
            );
            """);
        m.Sql("CREATE INDEX ix_invoices_supplier ON invoices(supplier_id);");
        m.Sql("""
            CREATE TABLE audit_log (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              negotiation_id TEXT NULL,
              supplier_id TEXT NULL,
              kind TEXT NOT NULL CHECK (kind IN ('STATE_CHANGE','CREDIT_MOVEMENT','PAYMENT_ATTEMPT','TREASURY_QUERY','AMBIGUITY_DETECTED','AMBIGUITY_RESOLVED','RESUMED_AFTER_RESTART','CREDIT_LIMIT_ASSIGNED')),
              from_status TEXT NULL,
              to_status TEXT NULL,
              actor TEXT NOT NULL,
              occurred_at INTEGER NOT NULL,
              credit_scope TEXT NULL,
              credit_movement TEXT NULL,
              amount_cents INTEGER NULL,
              attempt INTEGER NULL,
              outcome TEXT NULL,
              note TEXT NULL,
              correlation_id TEXT NOT NULL
            );
            """);
        m.Sql("CREATE INDEX ix_audit_negotiation ON audit_log(negotiation_id, id);");
        m.Sql("CREATE TRIGGER trg_audit_log_no_update BEFORE UPDATE ON audit_log BEGIN SELECT RAISE(ABORT, 'audit_log es inmutable'); END;");
        m.Sql("CREATE TRIGGER trg_audit_log_no_delete BEFORE DELETE ON audit_log BEGIN SELECT RAISE(ABORT, 'audit_log es inmutable'); END;");
        m.Sql("""
            CREATE TABLE idempotency_keys (
              caller_id TEXT NOT NULL,
              "key" TEXT NOT NULL,
              request_hash TEXT NOT NULL,
              status TEXT NOT NULL CHECK (status IN ('IN_PROGRESS', 'COMPLETED')),
              response_status INTEGER NULL,
              response_body TEXT NULL,
              correlation_id TEXT NOT NULL,
              locked_until INTEGER NOT NULL,
              created_at INTEGER NOT NULL,
              expires_at INTEGER NOT NULL,
              PRIMARY KEY (caller_id, "key")
            );
            """);
        m.Sql("CREATE INDEX ix_idempotency_expires ON idempotency_keys(expires_at);");
        m.Sql("""
            CREATE TABLE dev_settings (
              "key" TEXT NOT NULL PRIMARY KEY,
              value TEXT NOT NULL
            );
            """);
    }

    protected override void Down(MigrationBuilder m)
    {
        foreach (var table in new[] { "dev_settings", "idempotency_keys", "audit_log", "invoices", "users", "suppliers", "payers" })
        {
            m.Sql($"DROP TABLE IF EXISTS {table};");
        }
    }
}
