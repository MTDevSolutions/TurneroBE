using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TurnosFijos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SerieIndice",
                table: "Turnos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SerieTurnoId",
                table: "Turnos",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SeriesTurno",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    PacienteId = table.Column<int>(type: "integer", nullable: false),
                    SucursalId = table.Column<int>(type: "integer", nullable: false),
                    InicioBase = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DuracionMinutos = table.Column<int>(type: "integer", nullable: false),
                    IntervaloSemanas = table.Column<int>(type: "integer", nullable: false),
                    HastaFecha = table.Column<DateOnly>(type: "date", nullable: true),
                    CantidadSesiones = table.Column<int>(type: "integer", nullable: true),
                    ProximoIndice = table.Column<int>(type: "integer", nullable: false),
                    ProximoInicio = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Activa = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    Notas = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FechaAlta = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    FechaBaja = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeriesTurno", x => x.Id);
                    table.CheckConstraint("CK_SeriesTurno_DuracionMinutos", "\"DuracionMinutos\" > 0");
                    table.CheckConstraint("CK_SeriesTurno_IntervaloSemanas", "\"IntervaloSemanas\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_SeriesTurno_Pacientes",
                        column: x => x.PacienteId,
                        principalTable: "Pacientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SeriesTurno_Sucursales",
                        column: x => x.SucursalId,
                        principalTable: "Sucursales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SeriesTurno_Tenants",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_Turnos_SerieTurnoId_SerieIndice",
                table: "Turnos",
                columns: new[] { "SerieTurnoId", "SerieIndice" },
                unique: true,
                filter: "\"SerieTurnoId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SeriesTurno_PacienteId",
                table: "SeriesTurno",
                column: "PacienteId");

            migrationBuilder.CreateIndex(
                name: "IX_SeriesTurno_ProximoInicio_Activas",
                table: "SeriesTurno",
                column: "ProximoInicio",
                filter: "\"Activa\"");

            migrationBuilder.CreateIndex(
                name: "IX_SeriesTurno_SucursalId",
                table: "SeriesTurno",
                column: "SucursalId");

            migrationBuilder.CreateIndex(
                name: "IX_SeriesTurno_TenantId",
                table: "SeriesTurno",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_Turnos_SeriesTurno",
                table: "Turnos",
                column: "SerieTurnoId",
                principalTable: "SeriesTurno",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Turnos_SeriesTurno",
                table: "Turnos");

            migrationBuilder.DropTable(
                name: "SeriesTurno");

            migrationBuilder.DropIndex(
                name: "UX_Turnos_SerieTurnoId_SerieIndice",
                table: "Turnos");

            migrationBuilder.DropColumn(
                name: "SerieIndice",
                table: "Turnos");

            migrationBuilder.DropColumn(
                name: "SerieTurnoId",
                table: "Turnos");
        }
    }
}
