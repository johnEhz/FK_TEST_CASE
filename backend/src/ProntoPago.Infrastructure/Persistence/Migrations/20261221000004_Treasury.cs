using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProntoPago.Infrastructure.Persistence.Migrations;

/// <summary>Registro propio de la tesorería simulada (ADR-017): pagos ejecutados, únicos por referencia, y contador de fallas.</summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261221000004_Treasury")]
public sealed class Treasury : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            CREATE TABLE treasury_payments (
              reference TEXT NOT NULL PRIMARY KEY,
              negotiation_id TEXT NOT NULL,
              supplier_id TEXT NOT NULL,
              amount_cents INTEGER NOT NULL CHECK (amount_cents > 0),
              executed_at INTEGER NOT NULL
            );
            """);
        m.Sql("""
            CREATE TABLE treasury_attempts (
              reference TEXT NOT NULL PRIMARY KEY,
              failures INTEGER NOT NULL DEFAULT 0
            );
            """);
    }

    protected override void Down(MigrationBuilder m)
    {
        foreach (var table in new[] { "treasury_attempts", "treasury_payments" })
        {
            m.Sql($"DROP TABLE IF EXISTS {table};");
        }
    }
}
