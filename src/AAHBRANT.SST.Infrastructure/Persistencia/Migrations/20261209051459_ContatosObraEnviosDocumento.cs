using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ContatosObraEnviosDocumento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContatosObra",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Papel = table.Column<int>(type: "int", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Cargo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WhatsApp = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RecebeOcorrencias = table.Column<bool>(type: "bit", nullable: false),
                    RecebeRelatorios = table.Column<bool>(type: "bit", nullable: false),
                    RecebeDds = table.Column<bool>(type: "bit", nullable: false),
                    RecebeInspecoes = table.Column<bool>(type: "bit", nullable: false),
                    CanalPreferido = table.Column<int>(type: "int", nullable: false),
                    SubstitutoNome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    SubstitutoWhatsApp = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SubstitutoEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ConsentimentoWhatsAppEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConsentimentoWhatsAppRegistradoPor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_ContatosObra", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContatosObra_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EnviosDocumento",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TipoDocumento = table.Column<int>(type: "int", nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContatoObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Papel = table.Column<int>(type: "int", nullable: true),
                    DestinatarioNome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Destino = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Canal = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Erro = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EnviadoPorUsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EnviadoPorNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EnviadoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_EnviosDocumento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnviosDocumento_ContatosObra_ContatoObraId",
                        column: x => x.ContatoObraId,
                        principalTable: "ContatosObra",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EnviosDocumento_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContatosObra_ObraId_Papel",
                table: "ContatosObra",
                columns: new[] { "ObraId", "Papel" },
                unique: true,
                filter: "[Ativo] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_EnviosDocumento_ContatoObraId",
                table: "EnviosDocumento",
                column: "ContatoObraId");

            migrationBuilder.CreateIndex(
                name: "IX_EnviosDocumento_ObraId",
                table: "EnviosDocumento",
                column: "ObraId");

            migrationBuilder.CreateIndex(
                name: "IX_EnviosDocumento_TipoDocumento_DocumentoId",
                table: "EnviosDocumento",
                columns: new[] { "TipoDocumento", "DocumentoId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnviosDocumento");

            migrationBuilder.DropTable(
                name: "ContatosObra");
        }
    }
}
