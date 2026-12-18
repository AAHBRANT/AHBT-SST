using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class EmpresaTipoParecerAnalista : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "LiberacaoExcecaoAte",
                table: "Empresas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LiberacaoExcecaoEm",
                table: "Empresas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LiberacaoExcecaoMotivo",
                table: "Empresas",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LiberacaoExcecaoPor",
                table: "Empresas",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "LiberadaPorExcecao",
                table: "Empresas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Parecer",
                table: "Empresas",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ParecerEm",
                table: "Empresas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParecerPendenciasJson",
                table: "Empresas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParecerResumo",
                table: "Empresas",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Tipo",
                table: "Empresas",
                type: "int",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LiberacaoExcecaoAte",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "LiberacaoExcecaoEm",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "LiberacaoExcecaoMotivo",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "LiberacaoExcecaoPor",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "LiberadaPorExcecao",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "Parecer",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "ParecerEm",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "ParecerPendenciasJson",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "ParecerResumo",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "Tipo",
                table: "Empresas");
        }
    }
}
