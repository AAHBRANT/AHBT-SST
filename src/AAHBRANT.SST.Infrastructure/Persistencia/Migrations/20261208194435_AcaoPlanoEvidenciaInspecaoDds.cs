using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcaoPlanoEvidenciaInspecaoDds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EvidenciaDdsId",
                table: "AcoesPlano",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EvidenciaInspecaoId",
                table: "AcoesPlano",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AcoesPlano_EvidenciaDdsId",
                table: "AcoesPlano",
                column: "EvidenciaDdsId");

            migrationBuilder.CreateIndex(
                name: "IX_AcoesPlano_EvidenciaInspecaoId",
                table: "AcoesPlano",
                column: "EvidenciaInspecaoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AcoesPlano_EvidenciaDdsId",
                table: "AcoesPlano");

            migrationBuilder.DropIndex(
                name: "IX_AcoesPlano_EvidenciaInspecaoId",
                table: "AcoesPlano");

            migrationBuilder.DropColumn(
                name: "EvidenciaDdsId",
                table: "AcoesPlano");

            migrationBuilder.DropColumn(
                name: "EvidenciaInspecaoId",
                table: "AcoesPlano");
        }
    }
}
