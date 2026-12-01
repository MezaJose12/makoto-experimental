using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Makoto.Api.Migrations
{
    /// <inheritdoc />
    public partial class AjustesVoiceStudio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ajustes");
        }
    }
}
