using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AprovacaoChecklistModelo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AguardandoAprovacao",
                table: "ChecklistModelos",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "AprovadoEm",
                table: "ChecklistModelos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AprovadoPorUsuarioId",
                table: "ChecklistModelos",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AguardandoAprovacao",
                table: "ChecklistModelos");

            migrationBuilder.DropColumn(
                name: "AprovadoEm",
                table: "ChecklistModelos");

            migrationBuilder.DropColumn(
                name: "AprovadoPorUsuarioId",
                table: "ChecklistModelos");
        }
    }
}
