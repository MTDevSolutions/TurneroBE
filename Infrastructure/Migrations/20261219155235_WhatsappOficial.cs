using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class WhatsappOficial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_MensajesEntrantes_GatewayMensajeId",
                table: "MensajesEntrantes");

            migrationBuilder.AddColumn<DateTime>(
                name: "WhatsappOficialConectadoEn",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsappOficialNumero",
                table: "Tenants",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsappOficialPhoneNumberId",
                table: "Tenants",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AlterColumn<long>(
                name: "GatewayMensajeId",
                table: "MensajesEntrantes",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<string>(
                name: "MetaMensajeId",
                table: "MensajesEntrantes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Tenants_WhatsappOficialPhoneNumberId",
                table: "Tenants",
                column: "WhatsappOficialPhoneNumberId",
                unique: true,
                filter: "\"WhatsappOficialPhoneNumberId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_MensajesEntrantes_GatewayMensajeId",
                table: "MensajesEntrantes",
                column: "GatewayMensajeId",
                unique: true,
                filter: "\"GatewayMensajeId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_MensajesEntrantes_MetaMensajeId",
                table: "MensajesEntrantes",
                column: "MetaMensajeId",
                unique: true,
                filter: "\"MetaMensajeId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Tenants_WhatsappOficialPhoneNumberId",
                table: "Tenants");

            migrationBuilder.DropIndex(
                name: "UX_MensajesEntrantes_GatewayMensajeId",
                table: "MensajesEntrantes");

            migrationBuilder.DropIndex(
                name: "UX_MensajesEntrantes_MetaMensajeId",
                table: "MensajesEntrantes");

            migrationBuilder.DropColumn(
                name: "WhatsappOficialConectadoEn",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "WhatsappOficialNumero",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "WhatsappOficialPhoneNumberId",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "MetaMensajeId",
                table: "MensajesEntrantes");

            migrationBuilder.AlterColumn<long>(
                name: "GatewayMensajeId",
                table: "MensajesEntrantes",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_MensajesEntrantes_GatewayMensajeId",
                table: "MensajesEntrantes",
                column: "GatewayMensajeId",
                unique: true);
        }
    }
}
