using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Makoto.Api.Migrations
{
    /// <inheritdoc />
    public partial class TelemetriaPorPista : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "cliente_utc",
                table: "eventos_telemetria",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "pista",
                table: "eventos_telemetria",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "posicion_seg",
                table: "eventos_telemetria",
                type: "numeric(8,3)",
                precision: 8,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "valida",
                table: "eventos_telemetria",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_eventos_telemetria_sesion_id_pista",
                table: "eventos_telemetria",
                columns: new[] { "sesion_id", "pista" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_eventos_telemetria_sesion_id_pista",
                table: "eventos_telemetria");

            migrationBuilder.DropColumn(
                name: "cliente_utc",
                table: "eventos_telemetria");

            migrationBuilder.DropColumn(
                name: "pista",
                table: "eventos_telemetria");

            migrationBuilder.DropColumn(
                name: "posicion_seg",
                table: "eventos_telemetria");

            migrationBuilder.DropColumn(
                name: "valida",
                table: "eventos_telemetria");
        }
    }
}
