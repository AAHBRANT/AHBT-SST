using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarRastreioEnvioWhatsApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RastreiosEnvioWhatsApp",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntidadeTipo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    EntidadeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Documento = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CaminhoBotao = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContatoObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DestinatarioNome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DestinatarioPapel = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    DestinatarioEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TelefoneFinal = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    MensagemId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Token = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    EnviadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EntregueEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LidoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FalhouEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Erro = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    AbriuLinkEm = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_RastreiosEnvioWhatsApp", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RastreiosEnvioWhatsApp_EntidadeTipo_EntidadeId",
                table: "RastreiosEnvioWhatsApp",
                columns: new[] { "EntidadeTipo", "EntidadeId" });

            migrationBuilder.CreateIndex(
                name: "IX_RastreiosEnvioWhatsApp_MensagemId",
                table: "RastreiosEnvioWhatsApp",
                column: "MensagemId",
                unique: true,
                filter: "[MensagemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RastreiosEnvioWhatsApp_Token",
                table: "RastreiosEnvioWhatsApp",
                column: "Token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RastreiosEnvioWhatsApp");
        }
    }
}
