using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <summary>
    /// TUR-2: el email, la clave y el nombre pasan de Usuarios a la tabla nueva Accesos (la persona que entra),
    /// y cada Usuario queda como "esa persona en esa cuenta". ESCRITA A MANO: la generada borraba las columnas
    /// antes de crear Accesos y se perdían todas las claves. Orden: crear Accesos → copiar un Acceso por cada
    /// Usuario (mismo email, hash y nombre) → vincular y marcar aceptado → recién ahí sacar las columnas viejas.
    /// Nadie tiene que volver a poner su clave. El Down hace el camino inverso sin perder datos.
    /// </summary>
    public partial class AccesosVariasCuentas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. La tabla nueva.
            migrationBuilder.CreateTable(
                name: "Accesos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DebeCambiarClave = table.Column<bool>(type: "boolean", nullable: false),
                    Activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    FechaAlta = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Accesos", x => x.Id);
                });

            // 2. Las columnas nuevas de Usuarios, todavía opcionales.
            migrationBuilder.AddColumn<int>(
                name: "AccesoId",
                table: "Usuarios",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AceptadoEn",
                table: "Usuarios",
                type: "timestamp with time zone",
                nullable: true);

            // 3. Un Acceso por cada Usuario (el email ya era único global) y el vínculo. Los usuarios que existen
            //    son titulares de su cuenta: quedan aceptados. Acceso.Activo en true: el "activo" de cada cuenta
            //    sigue en Usuarios.Activo.
            migrationBuilder.Sql("""
                INSERT INTO "Accesos" ("Email", "PasswordHash", "Nombre", "DebeCambiarClave", "Activo", "FechaAlta")
                SELECT lower("Email"), "PasswordHash", "Nombre", false, true, now()
                FROM "Usuarios";

                UPDATE "Usuarios" AS u
                SET "AccesoId" = a."Id", "AceptadoEn" = now()
                FROM "Accesos" AS a
                WHERE a."Email" = lower(u."Email");
                """);

            // Si quedara algún usuario sin vincular, la migración frena acá (no se pierde nada: corre en una transacción).
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Usuarios" WHERE "AccesoId" IS NULL) THEN
                        RAISE EXCEPTION 'AccesosVariasCuentas: hay usuarios sin Acceso; no se sacan las columnas viejas.';
                    END IF;
                END $$;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "AccesoId",
                table: "Usuarios",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            // 4. Recién ahora, sin datos que perder, salen el índice y las columnas viejas.
            migrationBuilder.DropIndex(
                name: "IX_Usuarios_Email",
                table: "Usuarios");

            migrationBuilder.DropColumn(name: "Email", table: "Usuarios");
            migrationBuilder.DropColumn(name: "Nombre", table: "Usuarios");
            migrationBuilder.DropColumn(name: "PasswordHash", table: "Usuarios");

            // 5. Índices y FK.
            migrationBuilder.CreateIndex(
                name: "UX_Accesos_Email",
                table: "Accesos",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Usuarios_AccesoId_TenantId",
                table: "Usuarios",
                columns: new[] { "AccesoId", "TenantId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Usuarios_Accesos",
                table: "Usuarios",
                column: "AccesoId",
                principalTable: "Accesos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Vuelve email, clave y nombre a cada Usuario desde su Acceso. Si una persona trabaja en varias cuentas
            // (algo que solo existe desde TUR-2), el email ya no puede ser único por usuario: se frena el Down.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Usuarios" GROUP BY "AccesoId" HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'AccesosVariasCuentas (Down): hay personas en varias cuentas; no se puede volver al email por usuario.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(name: "FK_Usuarios_Accesos", table: "Usuarios");
            migrationBuilder.DropIndex(name: "UX_Usuarios_AccesoId_TenantId", table: "Usuarios");

            migrationBuilder.AddColumn<string>(
                name: "Email", table: "Usuarios", type: "character varying(255)", maxLength: 255, nullable: true);
            migrationBuilder.AddColumn<string>(
                name: "Nombre", table: "Usuarios", type: "character varying(150)", maxLength: 150, nullable: true);
            migrationBuilder.AddColumn<string>(
                name: "PasswordHash", table: "Usuarios", type: "character varying(255)", maxLength: 255, nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Usuarios" AS u
                SET "Email" = a."Email", "Nombre" = a."Nombre", "PasswordHash" = a."PasswordHash"
                FROM "Accesos" AS a
                WHERE a."Id" = u."AccesoId";
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Email", table: "Usuarios", type: "character varying(255)", maxLength: 255, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(255)", oldMaxLength: 255, oldNullable: true);
            migrationBuilder.AlterColumn<string>(
                name: "Nombre", table: "Usuarios", type: "character varying(150)", maxLength: 150, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(150)", oldMaxLength: 150, oldNullable: true);
            migrationBuilder.AlterColumn<string>(
                name: "PasswordHash", table: "Usuarios", type: "character varying(255)", maxLength: 255, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(255)", oldMaxLength: 255, oldNullable: true);

            migrationBuilder.CreateIndex(name: "IX_Usuarios_Email", table: "Usuarios", column: "Email", unique: true);

            migrationBuilder.DropColumn(name: "AccesoId", table: "Usuarios");
            migrationBuilder.DropColumn(name: "AceptadoEn", table: "Usuarios");
            migrationBuilder.DropTable(name: "Accesos");
        }
    }
}
