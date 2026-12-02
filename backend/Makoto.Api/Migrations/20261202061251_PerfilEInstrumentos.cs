using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Makoto.Api.Migrations
{
    /// <inheritdoc />
    public partial class PerfilEInstrumentos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "carrera",
                table: "datos_participante",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "perfil_utc",
                table: "datos_participante",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pregunta_abierta",
                table: "datos_participante",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<short[]>(
                name: "pss",
                table: "datos_participante",
                type: "smallint[]",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "pss_total",
                table: "datos_participante",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "semestre",
                table: "datos_participante",
                type: "smallint",
                nullable: true);

            migrationBuilder.InsertData(
                table: "instrumento_items",
                columns: new[] { "id", "activo", "codigo", "escala_max", "escala_min", "factor", "instrumento", "invertido", "orden", "texto_es" },
                values: new object[,]
                {
                    { 15, true, "INT_1", (short)7, (short)1, null, "INTENCION", false, 15, "Me gustaría que este asistente me acompañara cuando tenga estrés por los estudios." },
                    { 16, true, "INT_2", (short)7, (short)1, null, "INTENCION", false, 16, "Recomendaría este asistente a alguien que esté pasando por estrés académico." },
                    { 17, true, "ATN_1", (short)100, (short)0, null, "CONTROL", false, 17, "Para comprobar que lees con atención, mueve esta barra hasta el final (100)." },
                    { 18, true, "PSS_1", (short)4, (short)0, null, "PSS4", false, 18, "¿Te has sentido incapaz de controlar las cosas importantes de tu vida?" },
                    { 19, true, "PSS_2", (short)4, (short)0, null, "PSS4", true, 19, "¿Has confiado en tu capacidad para manejar tus problemas personales?" },
                    { 20, true, "PSS_3", (short)4, (short)0, null, "PSS4", true, 20, "¿Has sentido que las cosas te van bien?" },
                    { 21, true, "PSS_4", (short)4, (short)0, null, "PSS4", false, 21, "¿Has sentido que las dificultades se acumulan tanto que no puedes superarlas?" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_datos_participante_pss",
                table: "datos_participante",
                sql: "pss_total IS NULL OR pss_total BETWEEN 0 AND 16");

            migrationBuilder.AddCheckConstraint(
                name: "ck_datos_participante_semestre",
                table: "datos_participante",
                sql: "semestre IS NULL OR semestre BETWEEN 1 AND 12");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_datos_participante_pss",
                table: "datos_participante");

            migrationBuilder.DropCheckConstraint(
                name: "ck_datos_participante_semestre",
                table: "datos_participante");

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 16);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 17);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 18);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 19);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 20);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 21);

            migrationBuilder.DropColumn(
                name: "carrera",
                table: "datos_participante");

            migrationBuilder.DropColumn(
                name: "perfil_utc",
                table: "datos_participante");

            migrationBuilder.DropColumn(
                name: "pregunta_abierta",
                table: "datos_participante");

            migrationBuilder.DropColumn(
                name: "pss",
                table: "datos_participante");

            migrationBuilder.DropColumn(
                name: "pss_total",
                table: "datos_participante");

            migrationBuilder.DropColumn(
                name: "semestre",
                table: "datos_participante");
        }
    }
}
