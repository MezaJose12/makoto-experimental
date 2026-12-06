using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Makoto.Api.Migrations
{
    /// <inheritdoc />
    public partial class ModeloInicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "accesos_admin",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    fecha_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    usuario = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    evento = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    detalle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_accesos_admin", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ajustes",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    valor = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    actualizado_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ajustes", x => x.clave);
                });

            migrationBuilder.CreateTable(
                name: "condiciones_vocales",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    genero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nivel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    f0_objetivo_hz = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    f0_medido_hz = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    duracion_segundos = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    archivo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    voz_tts = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    intensidad_db = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    observaciones = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    certificado_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_condiciones_vocales", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "identity_roles",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    concurrency_stamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_identity_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "identity_usuarios",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    creado_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: true),
                    security_stamp = table.Column<string>(type: "text", nullable: true),
                    concurrency_stamp = table.Column<string>(type: "text", nullable: true),
                    phone_number = table.Column<string>(type: "text", nullable: true),
                    phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    access_failed_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_identity_usuarios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "instrumento_items",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    instrumento = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    codigo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    texto_es = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    factor = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    escala_min = table.Column<short>(type: "smallint", nullable: false),
                    escala_max = table.Column<short>(type: "smallint", nullable: false),
                    invertido = table.Column<bool>(type: "boolean", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_instrumento_items", x => x.id);
                    table.CheckConstraint("ck_instrumento_items_escala", "escala_min < escala_max");
                });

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

            migrationBuilder.CreateTable(
                name: "sesiones_experimentales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_participante = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    condicion_vocal_id = table.Column<int>(type: "integer", nullable: false),
                    orden_condiciones = table.Column<int[]>(type: "integer[]", nullable: false),
                    fila_orden = table.Column<int>(type: "integer", nullable: false),
                    pistas_escuchadas = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    consentimiento_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    consentimiento_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reservada_hasta_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    inicio_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    fin_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ranking_condiciones = table.Column<int[]>(type: "integer[]", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sesiones_experimentales", x => x.id);
                    table.ForeignKey(
                        name: "FK_sesiones_experimentales_condiciones_vocales_condicion_vocal~",
                        column: x => x.condicion_vocal_id,
                        principalTable: "condiciones_vocales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "identity_roles_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<string>(type: "text", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_identity_roles_claims", x => x.id);
                    table.ForeignKey(
                        name: "FK_identity_roles_claims_identity_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "identity_roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_usuarios_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<string>(type: "text", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_identity_usuarios_claims", x => x.id);
                    table.ForeignKey(
                        name: "FK_identity_usuarios_claims_identity_usuarios_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_usuarios_logins",
                columns: table => new
                {
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    provider_key = table.Column<string>(type: "text", nullable: false),
                    provider_display_name = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_identity_usuarios_logins", x => new { x.login_provider, x.provider_key });
                    table.ForeignKey(
                        name: "FK_identity_usuarios_logins_identity_usuarios_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_usuarios_roles",
                columns: table => new
                {
                    user_id = table.Column<string>(type: "text", nullable: false),
                    role_id = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_identity_usuarios_roles", x => new { x.user_id, x.role_id });
                    table.ForeignKey(
                        name: "FK_identity_usuarios_roles_identity_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "identity_roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_identity_usuarios_roles_identity_usuarios_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_usuarios_tokens",
                columns: table => new
                {
                    user_id = table.Column<string>(type: "text", nullable: false),
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_identity_usuarios_tokens", x => new { x.user_id, x.login_provider, x.name });
                    table.ForeignKey(
                        name: "FK_identity_usuarios_tokens_identity_usuarios_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "datos_participante",
                columns: table => new
                {
                    sesion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    edad = table.Column<short>(type: "smallint", nullable: false),
                    genero = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    experiencia_voz = table.Column<short>(type: "smallint", nullable: false),
                    carrera = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    semestre = table.Column<short>(type: "smallint", nullable: true),
                    pss = table.Column<short[]>(type: "smallint[]", nullable: true),
                    pss_total = table.Column<short>(type: "smallint", nullable: true),
                    perfil_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    observaciones = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    pregunta_abierta = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_datos_participante", x => x.sesion_id);
                    table.CheckConstraint("ck_datos_participante_edad", "edad BETWEEN 18 AND 99");
                    table.CheckConstraint("ck_datos_participante_experiencia", "experiencia_voz BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_datos_participante_pss", "pss_total IS NULL OR pss_total BETWEEN 0 AND 16");
                    table.CheckConstraint("ck_datos_participante_semestre", "semestre IS NULL OR semestre BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "FK_datos_participante_sesiones_experimentales_sesion_id",
                        column: x => x.sesion_id,
                        principalTable: "sesiones_experimentales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "evaluaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sesion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pista = table.Column<int>(type: "integer", nullable: false),
                    condicion_vocal_id = table.Column<int>(type: "integer", nullable: false),
                    genero_percibido = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tono = table.Column<short>(type: "smallint", nullable: false),
                    naturalidad = table.Column<short>(type: "smallint", nullable: false),
                    escucha_completa = table.Column<bool>(type: "boolean", nullable: false),
                    comentario = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    enviada_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evaluaciones", x => x.id);
                    table.CheckConstraint("ck_evaluaciones_naturalidad", "naturalidad BETWEEN 1 AND 7");
                    table.CheckConstraint("ck_evaluaciones_pista", "pista >= 1");
                    table.CheckConstraint("ck_evaluaciones_tono", "tono BETWEEN 1 AND 7");
                    table.ForeignKey(
                        name: "FK_evaluaciones_condiciones_vocales_condicion_vocal_id",
                        column: x => x.condicion_vocal_id,
                        principalTable: "condiciones_vocales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_evaluaciones_sesiones_experimentales_sesion_id",
                        column: x => x.sesion_id,
                        principalTable: "sesiones_experimentales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "eventos_telemetria",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    sesion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ocurrido_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    pista = table.Column<int>(type: "integer", nullable: true),
                    posicion_seg = table.Column<decimal>(type: "numeric(8,3)", precision: 8, scale: 3, nullable: true),
                    cliente_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    valida = table.Column<bool>(type: "boolean", nullable: true),
                    latencia_ms = table.Column<int>(type: "integer", nullable: true),
                    metadatos = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_eventos_telemetria", x => x.id);
                    table.ForeignKey(
                        name: "FK_eventos_telemetria_sesiones_experimentales_sesion_id",
                        column: x => x.sesion_id,
                        principalTable: "sesiones_experimentales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "respuestas_item",
                columns: table => new
                {
                    evaluacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<int>(type: "integer", nullable: false),
                    valor = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_respuestas_item", x => new { x.evaluacion_id, x.item_id });
                    table.ForeignKey(
                        name: "FK_respuestas_item_evaluaciones_evaluacion_id",
                        column: x => x.evaluacion_id,
                        principalTable: "evaluaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_respuestas_item_instrumento_items_item_id",
                        column: x => x.item_id,
                        principalTable: "instrumento_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "condiciones_vocales",
                columns: new[] { "id", "activa", "archivo", "certificado_utc", "codigo", "duracion_segundos", "f0_medido_hz", "f0_objetivo_hz", "genero", "intensidad_db", "nivel", "nombre", "observaciones", "orden", "origen", "sha256", "voz_tts" },
                values: new object[,]
                {
                    { 1, true, "f_grave.mp3", null, "F_GRAVE", null, null, 175m, "Femenino", null, "Grave", null, null, 1, "Azure", null, null },
                    { 2, true, "f_neutra.mp3", null, "F_NEUTRA", null, null, 210m, "Femenino", null, "Neutra", null, null, 2, "Azure", null, null },
                    { 3, true, "f_aguda.mp3", null, "F_AGUDA", null, null, 255m, "Femenino", null, "Aguda", null, null, 3, "Azure", null, null },
                    { 4, true, "m_grave.mp3", null, "M_GRAVE", null, null, 100m, "Masculino", null, "Grave", null, null, 4, "Azure", null, null },
                    { 5, true, "m_neutra.mp3", null, "M_NEUTRA", null, null, 118m, "Masculino", null, "Neutra", null, null, 5, "Azure", null, null },
                    { 6, true, "m_aguda.mp3", null, "M_AGUDA", null, null, 138m, "Masculino", null, "Aguda", null, null, 6, "Azure", null, null }
                });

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
                    { 14, true, "CAL_4", (short)7, (short)1, null, "CALIDEZ", false, 14, "sincera" },
                    { 15, true, "INT_1", (short)7, (short)1, null, "INTENCION", false, 15, "Me gustaría que este asistente me acompañara cuando tenga estrés por los estudios." },
                    { 16, true, "INT_2", (short)7, (short)1, null, "INTENCION", false, 16, "Recomendaría este asistente a alguien que esté pasando por estrés académico." },
                    { 17, true, "ATN_1", (short)100, (short)0, null, "CONTROL", false, 17, "Para comprobar que lees con atención, mueve esta barra hasta el final (100)." },
                    { 18, true, "PSS_1", (short)4, (short)0, null, "PSS4", false, 18, "¿Te has sentido incapaz de controlar las cosas importantes de tu vida?" },
                    { 19, true, "PSS_2", (short)4, (short)0, null, "PSS4", true, 19, "¿Has confiado en tu capacidad para manejar tus problemas personales?" },
                    { 20, true, "PSS_3", (short)4, (short)0, null, "PSS4", true, 20, "¿Has sentido que las cosas te van bien?" },
                    { 21, true, "PSS_4", (short)4, (short)0, null, "PSS4", false, 21, "¿Has sentido que las dificultades se acumulan tanto que no puedes superarlas?" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_accesos_admin_fecha_utc",
                table: "accesos_admin",
                column: "fecha_utc");

            migrationBuilder.CreateIndex(
                name: "IX_condiciones_vocales_activa_orden",
                table: "condiciones_vocales",
                columns: new[] { "activa", "orden" });

            migrationBuilder.CreateIndex(
                name: "IX_condiciones_vocales_codigo",
                table: "condiciones_vocales",
                column: "codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_evaluaciones_condicion_vocal_id",
                table: "evaluaciones",
                column: "condicion_vocal_id");

            migrationBuilder.CreateIndex(
                name: "IX_evaluaciones_sesion_id_pista",
                table: "evaluaciones",
                columns: new[] { "sesion_id", "pista" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_eventos_telemetria_sesion_id_pista",
                table: "eventos_telemetria",
                columns: new[] { "sesion_id", "pista" });

            migrationBuilder.CreateIndex(
                name: "IX_eventos_telemetria_sesion_id_tipo",
                table: "eventos_telemetria",
                columns: new[] { "sesion_id", "tipo" });

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "identity_roles",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_identity_roles_claims_role_id",
                table: "identity_roles_claims",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "identity_usuarios",
                column: "normalized_email");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "identity_usuarios",
                column: "normalized_user_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_identity_usuarios_claims_user_id",
                table: "identity_usuarios_claims",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_identity_usuarios_logins_user_id",
                table: "identity_usuarios_logins",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_identity_usuarios_roles_role_id",
                table: "identity_usuarios_roles",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "IX_instrumento_items_codigo",
                table: "instrumento_items",
                column: "codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_respuestas_item_item_id",
                table: "respuestas_item",
                column: "item_id");

            migrationBuilder.CreateIndex(
                name: "IX_sesiones_experimentales_codigo_participante",
                table: "sesiones_experimentales",
                column: "codigo_participante",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sesiones_experimentales_condicion_vocal_id_estado",
                table: "sesiones_experimentales",
                columns: new[] { "condicion_vocal_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "IX_sesiones_experimentales_fila_orden_estado",
                table: "sesiones_experimentales",
                columns: new[] { "fila_orden", "estado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "accesos_admin");

            migrationBuilder.DropTable(
                name: "ajustes");

            migrationBuilder.DropTable(
                name: "audios_voz");

            migrationBuilder.DropTable(
                name: "datos_participante");

            migrationBuilder.DropTable(
                name: "eventos_telemetria");

            migrationBuilder.DropTable(
                name: "identity_roles_claims");

            migrationBuilder.DropTable(
                name: "identity_usuarios_claims");

            migrationBuilder.DropTable(
                name: "identity_usuarios_logins");

            migrationBuilder.DropTable(
                name: "identity_usuarios_roles");

            migrationBuilder.DropTable(
                name: "identity_usuarios_tokens");

            migrationBuilder.DropTable(
                name: "respuestas_item");

            migrationBuilder.DropTable(
                name: "identity_roles");

            migrationBuilder.DropTable(
                name: "identity_usuarios");

            migrationBuilder.DropTable(
                name: "evaluaciones");

            migrationBuilder.DropTable(
                name: "instrumento_items");

            migrationBuilder.DropTable(
                name: "sesiones_experimentales");

            migrationBuilder.DropTable(
                name: "condiciones_vocales");
        }
    }
}
