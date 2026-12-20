using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ReleituraNumeroCertificadoIa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConfiguracoesReleituraCertificado",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReleituraAutomatica = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_ConfiguracoesReleituraCertificado", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LeiturasNumeroCertificado",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TreinamentoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Situacao = table.Column<int>(type: "int", nullable: false),
                    NumeroLido = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    NomeLido = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CursoLido = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DataLida = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NomeConfere = table.Column<bool>(type: "bit", nullable: true),
                    CursoConfere = table.Column<bool>(type: "bit", nullable: true),
                    DataConfere = table.Column<bool>(type: "bit", nullable: true),
                    Mensagem = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LidoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NumeroConfirmado = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ConfirmadoPorUsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConfirmadoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_LeiturasNumeroCertificado", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeiturasNumeroCertificado_Treinamentos_TreinamentoId",
                        column: x => x.TreinamentoId,
                        principalTable: "Treinamentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LeiturasNumeroCertificado_TreinamentoId",
                table: "LeiturasNumeroCertificado",
                column: "TreinamentoId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConfiguracoesReleituraCertificado");

            migrationBuilder.DropTable(
                name: "LeiturasNumeroCertificado");
        }
    }
}
