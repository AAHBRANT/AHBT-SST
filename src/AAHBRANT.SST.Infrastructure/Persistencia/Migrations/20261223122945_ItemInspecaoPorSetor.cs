using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ItemInspecaoPorSetor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Capacidade",
                table: "ItensInspecionaveis",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Local",
                table: "ItensInspecionaveis",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumeroCilindro",
                table: "ItensInspecionaveis",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Setor",
                table: "ItensInspecionaveis",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoExtintor",
                table: "ItensInspecionaveis",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ValidadeCarga",
                table: "ItensInspecionaveis",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ValidadeTesteHidrostatico",
                table: "ItensInspecionaveis",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Capacidade",
                table: "ItensInspecionaveis");

            migrationBuilder.DropColumn(
                name: "Local",
                table: "ItensInspecionaveis");

            migrationBuilder.DropColumn(
                name: "NumeroCilindro",
                table: "ItensInspecionaveis");

            migrationBuilder.DropColumn(
                name: "Setor",
                table: "ItensInspecionaveis");

            migrationBuilder.DropColumn(
                name: "TipoExtintor",
                table: "ItensInspecionaveis");

            migrationBuilder.DropColumn(
                name: "ValidadeCarga",
                table: "ItensInspecionaveis");

            migrationBuilder.DropColumn(
                name: "ValidadeTesteHidrostatico",
                table: "ItensInspecionaveis");
        }
    }
}
