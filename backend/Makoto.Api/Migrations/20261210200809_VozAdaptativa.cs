using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Makoto.Api.Migrations
{
    /// <inheritdoc />
    public partial class VozAdaptativa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "estilo_voz",
                table: "mensajes_agente",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tono",
                table: "mensajes_agente",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "autorreporte",
                table: "conversaciones_agente",
                type: "character varying(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "condicion_adaptacion",
                table: "conversaciones_agente",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "evaluacion",
                table: "conversaciones_agente",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "evaluada_utc",
                table: "conversaciones_agente",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "pets_total",
                table: "conversaciones_agente",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tono_actual",
                table: "conversaciones_agente",
                type: "character varying(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "tono_inicial",
                table: "conversaciones_agente",
                type: "character varying(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "estilo_voz",
                table: "mensajes_agente");

            migrationBuilder.DropColumn(
                name: "tono",
                table: "mensajes_agente");

            migrationBuilder.DropColumn(
                name: "autorreporte",
                table: "conversaciones_agente");

            migrationBuilder.DropColumn(
                name: "condicion_adaptacion",
                table: "conversaciones_agente");

            migrationBuilder.DropColumn(
                name: "evaluacion",
                table: "conversaciones_agente");

            migrationBuilder.DropColumn(
                name: "evaluada_utc",
                table: "conversaciones_agente");

            migrationBuilder.DropColumn(
                name: "pets_total",
                table: "conversaciones_agente");

            migrationBuilder.DropColumn(
                name: "tono_actual",
                table: "conversaciones_agente");

            migrationBuilder.DropColumn(
                name: "tono_inicial",
                table: "conversaciones_agente");
        }
    }
}
