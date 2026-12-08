using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Makoto.Api.Migrations
{
    /// <inheritdoc />
    public partial class AgenteConversacional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "agente_en_grupo",
                table: "condiciones_vocales",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "agente_proveedor",
                table: "condiciones_vocales",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "agente_voz_id",
                table: "condiciones_vocales",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "agente_voz_nombre",
                table: "condiciones_vocales",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "conversaciones_agente",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sesion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    condicion_vocal_id = table.Column<int>(type: "integer", nullable: true),
                    motivo_voz = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    proveedor = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    inicio_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    fin_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    crisis = table.Column<bool>(type: "boolean", nullable: false),
                    turnos = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_conversaciones_agente", x => x.id);
                    table.ForeignKey(
                        name: "FK_conversaciones_agente_condiciones_vocales_condicion_vocal_id",
                        column: x => x.condicion_vocal_id,
                        principalTable: "condiciones_vocales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_conversaciones_agente_sesiones_experimentales_sesion_id",
                        column: x => x.sesion_id,
                        principalTable: "sesiones_experimentales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mensajes_agente",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    conversacion_id = table.Column<int>(type: "integer", nullable: false),
                    rol = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    entrada = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    riesgo = table.Column<bool>(type: "boolean", nullable: false),
                    creado_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mensajes_agente", x => x.id);
                    table.ForeignKey(
                        name: "FK_mensajes_agente_conversaciones_agente_conversacion_id",
                        column: x => x.conversacion_id,
                        principalTable: "conversaciones_agente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "agente_proveedor", "agente_voz_id", "agente_voz_nombre" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 2,
                columns: new[] { "agente_proveedor", "agente_voz_id", "agente_voz_nombre" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 3,
                columns: new[] { "agente_proveedor", "agente_voz_id", "agente_voz_nombre" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 4,
                columns: new[] { "agente_proveedor", "agente_voz_id", "agente_voz_nombre" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 5,
                columns: new[] { "agente_proveedor", "agente_voz_id", "agente_voz_nombre" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "condiciones_vocales",
                keyColumn: "id",
                keyValue: 6,
                columns: new[] { "agente_proveedor", "agente_voz_id", "agente_voz_nombre" },
                values: new object[] { null, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_conversaciones_agente_condicion_vocal_id",
                table: "conversaciones_agente",
                column: "condicion_vocal_id");

            migrationBuilder.CreateIndex(
                name: "IX_conversaciones_agente_sesion_id",
                table: "conversaciones_agente",
                column: "sesion_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_mensajes_agente_conversacion_id_creado_utc",
                table: "mensajes_agente",
                columns: new[] { "conversacion_id", "creado_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mensajes_agente");

            migrationBuilder.DropTable(
                name: "conversaciones_agente");

            migrationBuilder.DropColumn(
                name: "agente_en_grupo",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "agente_proveedor",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "agente_voz_id",
                table: "condiciones_vocales");

            migrationBuilder.DropColumn(
                name: "agente_voz_nombre",
                table: "condiciones_vocales");
        }
    }
}
