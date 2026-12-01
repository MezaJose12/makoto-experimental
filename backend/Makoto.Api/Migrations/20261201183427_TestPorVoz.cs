using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Makoto.Api.Migrations
{
    /// <inheritdoc />
    public partial class TestPorVoz : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_evaluaciones_sesion_id",
                table: "evaluaciones");

            migrationBuilder.DropColumn(
                name: "tono_percibido",
                table: "evaluaciones");

            migrationBuilder.DropColumn(
                name: "experiencia_asistentes_voz",
                table: "datos_participante");

            migrationBuilder.DropColumn(
                name: "rango_edad",
                table: "datos_participante");

            migrationBuilder.AddColumn<int[]>(
                name: "ranking_condiciones",
                table: "sesiones_experimentales",
                type: "integer[]",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "comentario",
                table: "evaluaciones",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "condicion_vocal_id",
                table: "evaluaciones",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "escucha_completa",
                table: "evaluaciones",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "pista",
                table: "evaluaciones",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<short>(
                name: "tono",
                table: "evaluaciones",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<short>(
                name: "edad",
                table: "datos_participante",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<short>(
                name: "experiencia_voz",
                table: "datos_participante",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<string>(
                name: "observaciones",
                table: "datos_participante",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.InsertData(
                table: "instrumento_items",
                columns: new[] { "id", "activo", "codigo", "escala_max", "escala_min", "factor", "instrumento", "invertido", "orden", "texto_es" },
                values: new object[,]
                {
                    { 1, true, "PETS_E1", (short)100, (short)0, "ER", "PETS", false, 1, "El asistente tuvo en cuenta mi estado mental." },
                    { 2, true, "PETS_E2", (short)100, (short)0, "ER", "PETS", false, 2, "El asistente parecía emocionalmente inteligente." },
                    { 3, true, "PETS_E3", (short)100, (short)0, "ER", "PETS", false, 3, "El asistente expresó emociones." },
                    { 4, true, "PETS_E4", (short)100, (short)0, "ER", "PETS", false, 4, "El asistente se solidarizó conmigo." },
                    { 5, true, "PETS_E5", (short)100, (short)0, "ER", "PETS", false, 5, "El asistente mostró interés en mí." },
                    { 6, true, "PETS_E6", (short)100, (short)0, "ER", "PETS", false, 6, "El asistente me apoyó para afrontar una situación emocional." },
                    { 7, true, "PETS_U1", (short)100, (short)0, "UT", "PETS", false, 7, "El asistente entendió mis objetivos." },
                    { 8, true, "PETS_U2", (short)100, (short)0, "UT", "PETS", false, 8, "El asistente entendió mis necesidades." },
                    { 9, true, "PETS_U3", (short)100, (short)0, "UT", "PETS", false, 9, "Confié en el asistente." },
                    { 10, true, "PETS_U4", (short)100, (short)0, "UT", "PETS", false, 10, "El asistente entendió mis intenciones." },
                    { 11, true, "CAL_1", (short)7, (short)1, null, "CALIDEZ", false, 11, "cálida" },
                    { 12, true, "CAL_2", (short)7, (short)1, null, "CALIDEZ", false, 12, "amigable" },
                    { 13, true, "CAL_3", (short)7, (short)1, null, "CALIDEZ", false, 13, "bien intencionada" },
                    { 14, true, "CAL_4", (short)7, (short)1, null, "CALIDEZ", false, 14, "sincera" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_evaluaciones_condicion_vocal_id",
                table: "evaluaciones",
                column: "condicion_vocal_id");

            migrationBuilder.CreateIndex(
                name: "IX_evaluaciones_sesion_id_pista",
                table: "evaluaciones",
                columns: new[] { "sesion_id", "pista" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_evaluaciones_pista",
                table: "evaluaciones",
                sql: "pista >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_evaluaciones_tono",
                table: "evaluaciones",
                sql: "tono BETWEEN 1 AND 7");

            migrationBuilder.AddCheckConstraint(
                name: "ck_datos_participante_edad",
                table: "datos_participante",
                sql: "edad BETWEEN 18 AND 99");

            migrationBuilder.AddCheckConstraint(
                name: "ck_datos_participante_experiencia",
                table: "datos_participante",
                sql: "experiencia_voz BETWEEN 1 AND 5");

            migrationBuilder.AddForeignKey(
                name: "FK_evaluaciones_condiciones_vocales_condicion_vocal_id",
                table: "evaluaciones",
                column: "condicion_vocal_id",
                principalTable: "condiciones_vocales",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_evaluaciones_condiciones_vocales_condicion_vocal_id",
                table: "evaluaciones");

            migrationBuilder.DropIndex(
                name: "IX_evaluaciones_condicion_vocal_id",
                table: "evaluaciones");

            migrationBuilder.DropIndex(
                name: "IX_evaluaciones_sesion_id_pista",
                table: "evaluaciones");

            migrationBuilder.DropCheckConstraint(
                name: "ck_evaluaciones_pista",
                table: "evaluaciones");

            migrationBuilder.DropCheckConstraint(
                name: "ck_evaluaciones_tono",
                table: "evaluaciones");

            migrationBuilder.DropCheckConstraint(
                name: "ck_datos_participante_edad",
                table: "datos_participante");

            migrationBuilder.DropCheckConstraint(
                name: "ck_datos_participante_experiencia",
                table: "datos_participante");

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "instrumento_items",
                keyColumn: "id",
                keyValue: 14);

            migrationBuilder.DropColumn(
                name: "ranking_condiciones",
                table: "sesiones_experimentales");

            migrationBuilder.DropColumn(
                name: "comentario",
                table: "evaluaciones");

            migrationBuilder.DropColumn(
                name: "condicion_vocal_id",
                table: "evaluaciones");

            migrationBuilder.DropColumn(
                name: "escucha_completa",
                table: "evaluaciones");

            migrationBuilder.DropColumn(
                name: "pista",
                table: "evaluaciones");

            migrationBuilder.DropColumn(
                name: "tono",
                table: "evaluaciones");

            migrationBuilder.DropColumn(
                name: "edad",
                table: "datos_participante");

            migrationBuilder.DropColumn(
                name: "experiencia_voz",
                table: "datos_participante");

            migrationBuilder.DropColumn(
                name: "observaciones",
                table: "datos_participante");

            migrationBuilder.AddColumn<string>(
                name: "tono_percibido",
                table: "evaluaciones",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "experiencia_asistentes_voz",
                table: "datos_participante",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "rango_edad",
                table: "datos_participante",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_evaluaciones_sesion_id",
                table: "evaluaciones",
                column: "sesion_id",
                unique: true);
        }
    }
}
