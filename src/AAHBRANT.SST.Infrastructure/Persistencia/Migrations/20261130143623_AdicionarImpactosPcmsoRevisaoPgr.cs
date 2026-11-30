using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarImpactosPcmsoRevisaoPgr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ImpactosPcmsoRevisaoPgr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PgrId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NumeroRevisaoPgr = table.Column<int>(type: "int", nullable: true),
                    DataRevisaoPgrUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevisadoPorNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RetratoAnteriorJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RetratoNovoJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MudancasJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    QuantidadeMudancas = table.Column<int>(type: "int", nullable: false),
                    Situacao = table.Column<int>(type: "int", nullable: false),
                    ParecerIa = table.Column<int>(type: "int", nullable: true),
                    ParecerIaTexto = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ParecerIaJustificativa = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ParecerIaGeradoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TentativasParecerIa = table.Column<int>(type: "int", nullable: false),
                    ConfirmadoPorUsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConfirmadoPorNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ConfirmadoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Justificativa = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ParecerIaNaConfirmacao = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    PcmsoRevisaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolvidoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_ImpactosPcmsoRevisaoPgr", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ImpactosPcmsoRevisaoPgr_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImpactosPcmsoRevisaoPgr_Pgrs_PgrId",
                        column: x => x.PgrId,
                        principalTable: "Pgrs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImpactosPcmsoRevisaoPgr_ObraId_Situacao",
                table: "ImpactosPcmsoRevisaoPgr",
                columns: new[] { "ObraId", "Situacao" });

            migrationBuilder.CreateIndex(
                name: "IX_ImpactosPcmsoRevisaoPgr_PgrId",
                table: "ImpactosPcmsoRevisaoPgr",
                column: "PgrId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImpactosPcmsoRevisaoPgr");
        }
    }
}
