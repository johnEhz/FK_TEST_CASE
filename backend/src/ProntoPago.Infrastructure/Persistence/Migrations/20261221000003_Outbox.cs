using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProntoPago.Infrastructure.Persistence.Migrations;

/// <summary>Outbox de desembolso (ADR-007). Se escribe en la misma transacción que confirma.</summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261221000003_Outbox")]
public sealed class Outbox : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            CREATE TABLE outbox (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              message_id TEXT NOT NULL UNIQUE,
              type TEXT NOT NULL,
              negotiation_id TEXT NOT NULL REFERENCES negotiations(id),
              cycle INTEGER NOT NULL,
              attempt INTEGER NOT NULL DEFAULT 0,
              status TEXT NOT NULL CHECK (status IN ('PENDING', 'DONE')),
              available_at INTEGER NOT NULL,
              lease_owner TEXT NULL,
              lease_until INTEGER NULL,
              correlation_id TEXT NOT NULL,
              created_at INTEGER NOT NULL
            );
            """);
        m.Sql("CREATE INDEX ix_outbox_pending ON outbox(status, available_at);");
        m.Sql("CREATE INDEX ix_outbox_negotiation ON outbox(negotiation_id);");
    }

    protected override void Down(MigrationBuilder m)
    {
        m.Sql("DROP TABLE IF EXISTS outbox;");
    }
}
