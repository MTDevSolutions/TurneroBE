using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class HistorialTurnos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CreadoPorUsuarioId",
                table: "Turnos",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HistorialesTurno",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    TurnoId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: true),
                    Origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Accion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Detalle = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HistorialesTurno", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HistorialesTurno_Tenants",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HistorialesTurno_Turnos",
                        column: x => x.TurnoId,
                        principalTable: "Turnos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HistorialesTurno_Usuarios",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Turnos_CreadoPorUsuarioId",
                table: "Turnos",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_HistorialesTurno_TenantId_TurnoId_Fecha",
                table: "HistorialesTurno",
                columns: new[] { "TenantId", "TurnoId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_HistorialesTurno_TurnoId",
                table: "HistorialesTurno",
                column: "TurnoId");

            migrationBuilder.CreateIndex(
                name: "IX_HistorialesTurno_UsuarioId",
                table: "HistorialesTurno",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_Turnos_Usuarios_CreadoPor",
                table: "Turnos",
                column: "CreadoPorUsuarioId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Turnos_Usuarios_CreadoPor",
                table: "Turnos");

            migrationBuilder.DropTable(
                name: "HistorialesTurno");

            migrationBuilder.DropIndex(
                name: "IX_Turnos_CreadoPorUsuarioId",
                table: "Turnos");

            migrationBuilder.DropColumn(
                name: "CreadoPorUsuarioId",
                table: "Turnos");
        }
    }
}
