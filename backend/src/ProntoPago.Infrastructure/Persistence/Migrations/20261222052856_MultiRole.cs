using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProntoPago.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MultiRole : Migration
    {
        // Se escribe a mano el paso de datos: el rename que genera EF dejaria el rol como nombre. Copia role a user_roles y retira users.role.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_roles",
                columns: table => new
                {
                    user_id = table.Column<string>(type: "text", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_roles", x => new { x.user_id, x.role });
                    table.CheckConstraint("ck_user_roles_role", "role IN ('SUPPLIER', 'OPERATOR')");
                    table.ForeignKey(
                        name: "FK_user_roles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddColumn<string>(
                name: "display_name",
                table: "users",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("INSERT INTO user_roles (user_id, role) SELECT id, role FROM users;");
            migrationBuilder.Sql("UPDATE users SET display_name = email;");

            migrationBuilder.DropCheckConstraint(name: "ck_users_role", table: "users");
            migrationBuilder.DropCheckConstraint(name: "ck_users_supplier", table: "users");
            migrationBuilder.DropColumn(name: "role", table: "users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // shortcut: un usuario con dos roles vuelve con uno solo (SUPPLIER si lo tiene); la vuelta atras pierde el segundo rol.
            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "users",
                type: "text",
                nullable: false,
                defaultValue: "OPERATOR");

            migrationBuilder.Sql("UPDATE users u SET role = CASE WHEN EXISTS (SELECT 1 FROM user_roles r WHERE r.user_id = u.id AND r.role = 'SUPPLIER') THEN 'SUPPLIER' ELSE 'OPERATOR' END;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_role",
                table: "users",
                sql: "role IN ('SUPPLIER', 'OPERATOR')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_supplier",
                table: "users",
                sql: "(role = 'SUPPLIER' AND supplier_id IS NOT NULL) OR (role = 'OPERATOR' AND supplier_id IS NULL)");

            migrationBuilder.DropColumn(name: "display_name", table: "users");
            migrationBuilder.DropTable(name: "user_roles");
        }
    }
}