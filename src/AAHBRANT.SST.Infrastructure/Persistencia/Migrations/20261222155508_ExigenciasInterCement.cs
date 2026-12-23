using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ExigenciasInterCement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExigenciasInterCementDesde",
                table: "Obras",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CompetenciasExigenciaCliente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Ano = table.Column<int>(type: "int", nullable: false),
                    Mes = table.Column<int>(type: "int", nullable: false),
                    Situacao = table.Column<int>(type: "int", nullable: false),
                    DataEnvio = table.Column<DateTime>(type: "date", nullable: true),
                    MotivoReprovacao = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Observacoes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_CompetenciasExigenciaCliente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompetenciasExigenciaCliente_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DesviosExigenciaCliente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Origem = table.Column<int>(type: "int", nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Nivel = table.Column<int>(type: "int", nullable: false),
                    DataConstatacao = table.Column<DateTime>(type: "date", nullable: false),
                    Local = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Descricao = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    MedidaImediata = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DataNotificacao = table.Column<DateTime>(type: "date", nullable: true),
                    DataDefesa = table.Column<DateTime>(type: "date", nullable: true),
                    Defesa = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Resultado = table.Column<int>(type: "int", nullable: false),
                    DataComunicacao = table.Column<DateTime>(type: "date", nullable: true),
                    ComunicadoA = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    EvidenciaNome = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    EvidenciaContentType = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    EvidenciaConteudo = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DesviosExigenciaCliente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DesviosExigenciaCliente_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentosExigenciaCliente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Titulo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ResponsavelTecnico = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DataEmissao = table.Column<DateTime>(type: "date", nullable: true),
                    DataValidade = table.Column<DateTime>(type: "date", nullable: true),
                    Situacao = table.Column<int>(type: "int", nullable: false),
                    DataEnvio = table.Column<DateTime>(type: "date", nullable: true),
                    MotivoReprovacao = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Observacoes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ArquivoNome = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    ArquivoContentType = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ArquivoConteudo = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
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
                    table.PrimaryKey("PK_DocumentosExigenciaCliente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentosExigenciaCliente_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompetenciasExigenciaCliente_ObraId_Ano_Mes",
                table: "CompetenciasExigenciaCliente",
                columns: new[] { "ObraId", "Ano", "Mes" },
                unique: true,
                filter: "[Ativo] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_DesviosExigenciaCliente_ObraId_Codigo_DataConstatacao",
                table: "DesviosExigenciaCliente",
                columns: new[] { "ObraId", "Codigo", "DataConstatacao" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosExigenciaCliente_ObraId",
                table: "DocumentosExigenciaCliente",
                column: "ObraId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompetenciasExigenciaCliente");

            migrationBuilder.DropTable(
                name: "DesviosExigenciaCliente");

            migrationBuilder.DropTable(
                name: "DocumentosExigenciaCliente");

            migrationBuilder.DropColumn(
                name: "ExigenciasInterCementDesde",
                table: "Obras");
        }
    }
}
