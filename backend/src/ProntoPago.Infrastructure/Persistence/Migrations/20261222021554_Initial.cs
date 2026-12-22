using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ProntoPago.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    negotiation_id = table.Column<string>(type: "text", nullable: true),
                    supplier_id = table.Column<string>(type: "text", nullable: true),
                    kind = table.Column<string>(type: "text", nullable: false),
                    from_status = table.Column<string>(type: "text", nullable: true),
                    to_status = table.Column<string>(type: "text", nullable: true),
                    actor = table.Column<string>(type: "text", nullable: false),
                    occurred_at = table.Column<long>(type: "bigint", nullable: false),
                    credit_scope = table.Column<string>(type: "text", nullable: true),
                    credit_movement = table.Column<string>(type: "text", nullable: true),
                    amount_cents = table.Column<long>(type: "bigint", nullable: true),
                    attempt = table.Column<int>(type: "integer", nullable: true),
                    outcome = table.Column<string>(type: "text", nullable: true),
                    note = table.Column<string>(type: "text", nullable: true),
                    correlation_id = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_log", x => x.id);
                    table.CheckConstraint("ck_audit_log_kind", "kind IN ('STATE_CHANGE','CREDIT_MOVEMENT','PAYMENT_ATTEMPT','TREASURY_QUERY','AMBIGUITY_DETECTED','AMBIGUITY_RESOLVED','RESUMED_AFTER_RESTART','CREDIT_LIMIT_ASSIGNED')");
                });

            migrationBuilder.CreateTable(
                name: "dev_settings",
                columns: table => new
                {
                    key = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dev_settings", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "idempotency_keys",
                columns: table => new
                {
                    caller_id = table.Column<string>(type: "text", nullable: false),
                    key = table.Column<string>(type: "text", nullable: false),
                    request_hash = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    response_status = table.Column<int>(type: "integer", nullable: true),
                    response_body = table.Column<string>(type: "text", nullable: true),
                    correlation_id = table.Column<string>(type: "text", nullable: false),
                    locked_until = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<long>(type: "bigint", nullable: false),
                    expires_at = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_idempotency_keys", x => new { x.caller_id, x.key });
                    table.CheckConstraint("ck_idempotency_status", "status IN ('IN_PROGRESS', 'COMPLETED')");
                });

            migrationBuilder.CreateTable(
                name: "payers",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    limit_cents = table.Column<long>(type: "bigint", nullable: false),
                    reserved_cents = table.Column<long>(type: "bigint", nullable: false),
                    used_cents = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payers", x => x.id);
                    table.CheckConstraint("ck_payers_balance", "reserved_cents >= 0 AND used_cents >= 0 AND reserved_cents + used_cents <= limit_cents");
                });

            migrationBuilder.CreateTable(
                name: "treasury_attempts",
                columns: table => new
                {
                    reference = table.Column<string>(type: "text", nullable: false),
                    failures = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_treasury_attempts", x => x.reference);
                });

            migrationBuilder.CreateTable(
                name: "treasury_payments",
                columns: table => new
                {
                    reference = table.Column<string>(type: "text", nullable: false),
                    negotiation_id = table.Column<string>(type: "text", nullable: false),
                    supplier_id = table.Column<string>(type: "text", nullable: false),
                    amount_cents = table.Column<long>(type: "bigint", nullable: false),
                    executed_at = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_treasury_payments", x => x.reference);
                });

            migrationBuilder.CreateTable(
                name: "suppliers",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    payer_id = table.Column<string>(type: "character varying(20)", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    limit_cents = table.Column<long>(type: "bigint", nullable: true),
                    reserved_cents = table.Column<long>(type: "bigint", nullable: false),
                    used_cents = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_suppliers", x => x.id);
                    table.CheckConstraint("ck_suppliers_limit", "limit_cents IS NULL OR reserved_cents + used_cents <= limit_cents");
                    table.CheckConstraint("ck_suppliers_nonnegative", "reserved_cents >= 0 AND used_cents >= 0");
                    table.ForeignKey(
                        name: "FK_suppliers_payers_payer_id",
                        column: x => x.payer_id,
                        principalTable: "payers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "negotiations",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    supplier_id = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    value_date = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<long>(type: "bigint", nullable: false),
                    expires_at = table.Column<long>(type: "bigint", nullable: false),
                    confirmed_at = table.Column<long>(type: "bigint", nullable: true),
                    total_amount_cents = table.Column<long>(type: "bigint", nullable: false),
                    total_discount_cents = table.Column<long>(type: "bigint", nullable: false),
                    total_commission_cents = table.Column<long>(type: "bigint", nullable: false),
                    total_net_cents = table.Column<long>(type: "bigint", nullable: false),
                    payment_reference = table.Column<string>(type: "text", nullable: true),
                    disbursement_cycle = table.Column<int>(type: "integer", nullable: false),
                    payment_unconfirmed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_negotiations", x => x.id);
                    table.CheckConstraint("ck_negotiations_net", "total_net_cents > 0");
                    table.CheckConstraint("ck_negotiations_status", "status IN ('QUOTED','CONFIRMED','CANCELLED','EXPIRED','DISBURSING','DISBURSED','DISBURSEMENT_FAILED','CLOSED')");
                    table.ForeignKey(
                        name: "FK_negotiations_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    email = table.Column<string>(type: "text", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false),
                    supplier_id = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                    table.CheckConstraint("ck_users_role", "role IN ('SUPPLIER', 'OPERATOR')");
                    table.CheckConstraint("ck_users_supplier", "(role = 'SUPPLIER' AND supplier_id IS NOT NULL) OR (role = 'OPERATOR' AND supplier_id IS NULL)");
                    table.ForeignKey(
                        name: "FK_users_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invoices",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    supplier_id = table.Column<string>(type: "text", nullable: false),
                    amount_cents = table.Column<long>(type: "bigint", nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    negotiation_id = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invoices", x => x.id);
                    table.CheckConstraint("ck_invoices_amount", "amount_cents > 0");
                    table.CheckConstraint("ck_invoices_status", "status IN ('AVAILABLE', 'RESERVED', 'NEGOTIATED', 'BLOCKED')");
                    table.ForeignKey(
                        name: "FK_invoices_negotiations_negotiation_id",
                        column: x => x.negotiation_id,
                        principalTable: "negotiations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invoices_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outbox",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    message_id = table.Column<string>(type: "text", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    negotiation_id = table.Column<string>(type: "text", nullable: false),
                    cycle = table.Column<int>(type: "integer", nullable: false),
                    attempt = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    available_at = table.Column<long>(type: "bigint", nullable: false),
                    lease_owner = table.Column<string>(type: "text", nullable: true),
                    lease_until = table.Column<long>(type: "bigint", nullable: true),
                    correlation_id = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox", x => x.id);
                    table.CheckConstraint("ck_outbox_status", "status IN ('PENDING', 'DONE')");
                    table.ForeignKey(
                        name: "FK_outbox_negotiations_negotiation_id",
                        column: x => x.negotiation_id,
                        principalTable: "negotiations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "negotiation_items",
                columns: table => new
                {
                    negotiation_id = table.Column<string>(type: "text", nullable: false),
                    invoice_id = table.Column<string>(type: "text", nullable: false),
                    amount_cents = table.Column<long>(type: "bigint", nullable: false),
                    term_days = table.Column<int>(type: "integer", nullable: false),
                    annual_rate = table.Column<string>(type: "text", nullable: false),
                    discount_cents = table.Column<long>(type: "bigint", nullable: false),
                    commission_cents = table.Column<long>(type: "bigint", nullable: false),
                    net_cents = table.Column<long>(type: "bigint", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_negotiation_items", x => new { x.negotiation_id, x.invoice_id });
                    table.CheckConstraint("ck_negotiation_items_net", "net_cents > 0");
                    table.ForeignKey(
                        name: "FK_negotiation_items_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_negotiation_items_negotiations_negotiation_id",
                        column: x => x.negotiation_id,
                        principalTable: "negotiations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_negotiation",
                table: "audit_log",
                columns: new[] { "negotiation_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_idempotency_expires",
                table: "idempotency_keys",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_invoices_negotiation_id",
                table: "invoices",
                column: "negotiation_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_supplier",
                table: "invoices",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ux_negotiation_items_active_invoice",
                table: "negotiation_items",
                column: "invoice_id",
                unique: true,
                filter: "is_active");

            migrationBuilder.CreateIndex(
                name: "IX_negotiations_payment_reference",
                table: "negotiations",
                column: "payment_reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_negotiations_supplier",
                table: "negotiations",
                columns: new[] { "supplier_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_outbox_message_id",
                table: "outbox",
                column: "message_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_outbox_negotiation",
                table: "outbox",
                column: "negotiation_id");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pending",
                table: "outbox",
                columns: new[] { "status", "available_at" });

            migrationBuilder.CreateIndex(
                name: "IX_suppliers_payer_id",
                table: "suppliers",
                column: "payer_id");

            migrationBuilder.CreateIndex(
                name: "IX_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_supplier_id",
                table: "users",
                column: "supplier_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "dev_settings");

            migrationBuilder.DropTable(
                name: "idempotency_keys");

            migrationBuilder.DropTable(
                name: "negotiation_items");

            migrationBuilder.DropTable(
                name: "outbox");

            migrationBuilder.DropTable(
                name: "treasury_attempts");

            migrationBuilder.DropTable(
                name: "treasury_payments");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "invoices");

            migrationBuilder.DropTable(
                name: "negotiations");

            migrationBuilder.DropTable(
                name: "suppliers");

            migrationBuilder.DropTable(
                name: "payers");
        }
    }
}
