using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Makoto.Api.Migrations
{
    /// <inheritdoc />
    public partial class VocesDinamicas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "nivel",
                table: "condiciones_vocales",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<decimal>(
                name: "f0_objetivo_hz",
                table: "condiciones_vocales",
                type: "numeric(5,1)",
                precision: 5,
                scale: 1,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(5,1)",
                oldPrecision: 5,
                oldScale: 1);

            migrationBuilder.AddColumn<bool>(
                name: "activa",
                table: "condiciones_vocales",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "certificado_utc",
                table: "condiciones_vocales",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "intensidad_db",
                table: "condiciones_vocales",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nombre",
                table: "condiciones_vocales",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "observaciones",
                table: "condiciones_vocales",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "orden",
                table: "condiciones_vocales",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "origen",
                table: "condiciones_vocales",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "audios_voz",
                columns: table => new
                {
                    condicion_vocal_id = table.Column<int>(type: "integer", nullable: false),
                    mp3 = table.Column<byte[]>(type: "bytea", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    creado_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audios_voz", x => x.condicion_vocal_id);
                    table.ForeignKey(
                        name: "FK_audios_voz_condiciones_vocales_condicion_vocal_id",
                        column: x => x.condicion_vocal_id,
                        principalTable: "condiciones_vocales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "activa", "certificado_utc", "intensidad_db", "nombre", "observaciones", "orden", "origen" },
                values: new object[] { true, null, null, null, null, 1, "Azure" });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 2,
                columns: new[] { "activa", "certificado_utc", "intensidad_db", "nombre", "observaciones", "orden", "origen" },
                values: new object[] { true, null, null, null, null, 2, "Azure" });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 3,
                columns: new[] { "activa", "certificado_utc", "intensidad_db", "nombre", "observaciones", "orden", "origen" },
                values: new object[] { true, null, null, null, null, 3, "Azure" });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 4,
                columns: new[] { "activa", "certificado_utc", "intensidad_db", "nombre", "observaciones", "orden", "origen" },
                values: new object[] { true, null, null, null, null, 4, "Azure" });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 5,
                columns: new[] { "activa", "certificado_utc", "intensidad_db", "nombre", "observaciones", "orden", "origen" },
                values: new object[] { true, null, null, null, null, 5, "Azure" });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 6,
                columns: new[] { "activa", "certificado_utc", "intensidad_db", "nombre", "observaciones", "orden", "origen" },
                values: new object[] { true, null, null, null, null, 6, "Azure" });

            migrationBuilder.CreateIndex(
                name: "IX_condiciones_vocales_activa_orden",
                table: "condiciones_vocales",
                columns: new[] { "activa", "orden" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audios_voz");

            migrationBuilder.DropIndex(
                name: "IX_condiciones_vocales_activa_orden",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "activa",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "certificado_utc",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "intensidad_db",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "nombre",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "observaciones",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "orden",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "origen",
                table: "condiciones_vocales");

            migrationBuilder.AlterColumn<string>(
                name: "nivel",
                table: "condiciones_vocales",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "f0_objetivo_hz",
                table: "condiciones_vocales",
                type: "numeric(5,1)",
                precision: 5,
                scale: 1,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(5,1)",
                oldPrecision: 5,
                oldScale: 1,
                oldNullable: true);
        }
    }
}
