using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProntoPago.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261221000002_Quotes")]
public sealed class Quotes : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            CREATE TABLE negotiations (
              id TEXT NOT NULL PRIMARY KEY,
              supplier_id TEXT NOT NULL REFERENCES suppliers(id),
              status TEXT NOT NULL CHECK (status IN ('QUOTED','CONFIRMED','CANCELLED','EXPIRED','DISBURSING','DISBURSED','DISBURSEMENT_FAILED','CLOSED')),
              version INTEGER NOT NULL DEFAULT 0,
              value_date TEXT NOT NULL,
              created_at INTEGER NOT NULL,
              expires_at INTEGER NOT NULL,
              confirmed_at INTEGER NULL,
              total_amount_cents INTEGER NOT NULL,
              total_discount_cents INTEGER NOT NULL,
              total_commission_cents INTEGER NOT NULL,
              total_net_cents INTEGER NOT NULL CHECK (total_net_cents > 0),
              payment_reference TEXT NULL UNIQUE,
              disbursement_cycle INTEGER NOT NULL DEFAULT 0,
              payment_unconfirmed INTEGER NOT NULL DEFAULT 0
            );
            """);
        m.Sql("CREATE INDEX ix_negotiations_supplier ON negotiations(supplier_id, created_at DESC);");
        m.Sql("""
            CREATE TABLE negotiation_items (
              negotiation_id TEXT NOT NULL REFERENCES negotiations(id),
              invoice_id TEXT NOT NULL REFERENCES invoices(id),
              amount_cents INTEGER NOT NULL,
              term_days INTEGER NOT NULL,
              annual_rate TEXT NOT NULL,
              discount_cents INTEGER NOT NULL,
              commission_cents INTEGER NOT NULL,
              net_cents INTEGER NOT NULL CHECK (net_cents > 0),
              is_active INTEGER NOT NULL DEFAULT 0,
              PRIMARY KEY (negotiation_id, invoice_id)
            );
            """);
        // RN-08: una factura no puede estar en dos negociaciones activas. Simular inserta con is_active = 0 (ADR-005).
        m.Sql("CREATE UNIQUE INDEX ux_negotiation_items_active_invoice ON negotiation_items(invoice_id) WHERE is_active = 1;");
    }

    protected override void Down(MigrationBuilder m)
    {
        foreach (var table in new[] { "negotiation_items", "negotiations" })
        {
            m.Sql($"DROP TABLE IF EXISTS {table};");
        }
    }
}
