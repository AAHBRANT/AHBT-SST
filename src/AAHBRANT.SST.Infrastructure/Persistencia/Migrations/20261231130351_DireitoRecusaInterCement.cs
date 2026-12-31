using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DireitoRecusaInterCement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DireitosRecusa",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Data = table.Column<DateTime>(type: "date", nullable: false),
                    Empresa = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    GestorImediato = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NomeIdentificou = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PessoasEnvolvidas = table.Column<int>(type: "int", nullable: false),
                    Local = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OrigemAtividade = table.Column<int>(type: "int", nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    Riscos = table.Column<int>(type: "int", nullable: false),
                    OutroRisco = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    RiscoProcede = table.Column<bool>(type: "bit", nullable: true),
                    PossivelControlar = table.Column<bool>(type: "bit", nullable: true),
                    RecomendacoesGestao = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    AvaliadorGestao = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DataAvaliacaoGestao = table.Column<DateTime>(type: "date", nullable: true),
                    AcaoAdequada = table.Column<bool>(type: "bit", nullable: true),
                    ComentariosSst = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    AvaliadorSst = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DataAvaliacaoSst = table.Column<DateTime>(type: "date", nullable: true),
                    RiscoEliminado = table.Column<bool>(type: "bit", nullable: true),
                    AindaExisteRisco = table.Column<bool>(type: "bit", nullable: true),
                    ResponsavelEncerramento = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DataEncerramento = table.Column<DateTime>(type: "date", nullable: true),
                    DataDivulgacao = table.Column<DateTime>(type: "date", nullable: true),
                    FormaDivulgacao = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AssinadoNome = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    AssinadoContentType = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    AssinadoConteudo = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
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
                    table.PrimaryKey("PK_DireitosRecusa", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DireitosRecusa_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DireitosRecusa_Numero",
                table: "DireitosRecusa",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DireitosRecusa_ObraId",
                table: "DireitosRecusa",
                column: "ObraId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DireitosRecusa");
        }
    }
}
