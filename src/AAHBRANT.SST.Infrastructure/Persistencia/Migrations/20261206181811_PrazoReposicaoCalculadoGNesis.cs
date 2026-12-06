using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PrazoReposicaoCalculadoGNesis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EmitidoEm",
                table: "PedidosGNesisItens",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PrimeiroRecebimentoEm",
                table: "PedidosGNesisItens",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PrazoReposicaoEpiAmostras",
                table: "Obras",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PrazoReposicaoEpiCalculadoEmUtc",
                table: "Obras",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmitidoEm",
                table: "PedidosGNesisItens");

            migrationBuilder.DropColumn(
                name: "PrimeiroRecebimentoEm",
                table: "PedidosGNesisItens");

            migrationBuilder.DropColumn(
                name: "PrazoReposicaoEpiAmostras",
                table: "Obras");

            migrationBuilder.DropColumn(
                name: "PrazoReposicaoEpiCalculadoEmUtc",
                table: "Obras");
        }
    }
}
