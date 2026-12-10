using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class EnviosAutomaticosUnificados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EntregueEm",
                table: "RelatorioEnvios",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FalhouEm",
                table: "RelatorioEnvios",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LidoEm",
                table: "RelatorioEnvios",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MensagemId",
                table: "RelatorioEnvios",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AuditoriaAssinaturas",
                table: "DestinatariosRelatorio",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DocumentoParaAssinar",
                table: "DestinatariosRelatorio",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ItensVencidos",
                table: "DestinatariosRelatorio",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AvisarFalha",
                table: "ConfiguracoesEnvioAgendado",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "Canais",
                table: "ConfiguracoesEnvioAgendado",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DestinatariosIniciaisEm",
                table: "ConfiguracoesEnvioAgendado",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiasSemana",
                table: "ConfiguracoesEnvioAgendado",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "Horario",
                table: "ConfiguracoesEnvioAgendado",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Opcoes",
                table: "ConfiguracoesEnvioAgendado",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PausasEnvioObra",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PausadoDe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PausadoAte = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AlteradoPorNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Origem = table.Column<int>(type: "int", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PausasEnvioObra", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RelatorioEnvios_MensagemId",
                table: "RelatorioEnvios",
                column: "MensagemId");

            migrationBuilder.CreateIndex(
                name: "IX_PausasEnvioObra_Tipo_ObraId",
                table: "PausasEnvioObra",
                columns: new[] { "Tipo", "ObraId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PausasEnvioObra");

            migrationBuilder.DropIndex(
                name: "IX_RelatorioEnvios_MensagemId",
                table: "RelatorioEnvios");

            migrationBuilder.DropColumn(
                name: "EntregueEm",
                table: "RelatorioEnvios");

            migrationBuilder.DropColumn(
                name: "FalhouEm",
                table: "RelatorioEnvios");

            migrationBuilder.DropColumn(
                name: "LidoEm",
                table: "RelatorioEnvios");

            migrationBuilder.DropColumn(
                name: "MensagemId",
                table: "RelatorioEnvios");

            migrationBuilder.DropColumn(
                name: "AuditoriaAssinaturas",
                table: "DestinatariosRelatorio");

            migrationBuilder.DropColumn(
                name: "DocumentoParaAssinar",
                table: "DestinatariosRelatorio");

            migrationBuilder.DropColumn(
                name: "ItensVencidos",
                table: "DestinatariosRelatorio");

            migrationBuilder.DropColumn(
                name: "AvisarFalha",
                table: "ConfiguracoesEnvioAgendado");

            migrationBuilder.DropColumn(
                name: "Canais",
                table: "ConfiguracoesEnvioAgendado");

            migrationBuilder.DropColumn(
                name: "DestinatariosIniciaisEm",
                table: "ConfiguracoesEnvioAgendado");

            migrationBuilder.DropColumn(
                name: "DiasSemana",
                table: "ConfiguracoesEnvioAgendado");

            migrationBuilder.DropColumn(
                name: "Horario",
                table: "ConfiguracoesEnvioAgendado");

            migrationBuilder.DropColumn(
                name: "Opcoes",
                table: "ConfiguracoesEnvioAgendado");
        }
    }
}
