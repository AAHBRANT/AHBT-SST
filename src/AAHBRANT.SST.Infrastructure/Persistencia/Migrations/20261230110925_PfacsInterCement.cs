using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PfacsInterCement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Pfacs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Revisao = table.Column<int>(type: "int", nullable: false),
                    AtividadeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AtividadeNome = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Area = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Equipamento = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Rotineira = table.Column<bool>(type: "bit", nullable: false),
                    DataElaboracao = table.Column<DateTime>(type: "date", nullable: false),
                    DataVencimento = table.Column<DateTime>(type: "date", nullable: true),
                    ConteudoJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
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
                    table.PrimaryKey("PK_Pfacs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Pfacs_Atividades_AtividadeId",
                        column: x => x.AtividadeId,
                        principalTable: "Atividades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Pfacs_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PfacsAnexos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PfacsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    ArquivoNome = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ArquivoContentType = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ArquivoConteudo = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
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
                    table.PrimaryKey("PK_PfacsAnexos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PfacsAnexos_Pfacs_PfacsId",
                        column: x => x.PfacsId,
                        principalTable: "Pfacs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Pfacs_AtividadeId",
                table: "Pfacs",
                column: "AtividadeId");

            migrationBuilder.CreateIndex(
                name: "IX_Pfacs_Numero",
                table: "Pfacs",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Pfacs_ObraId",
                table: "Pfacs",
                column: "ObraId");

            migrationBuilder.CreateIndex(
                name: "IX_PfacsAnexos_PfacsId",
                table: "PfacsAnexos",
                column: "PfacsId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PfacsAnexos");

            migrationBuilder.DropTable(
                name: "Pfacs");
        }
    }
}
