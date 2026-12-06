using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarPedidosGNesisItens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PedidosGNesisItens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PedidoCodigo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ItemExternoId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ObraCodigo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProdutoCodigo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Unidade = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    StatusPedido = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PrazoOriginal = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PrazoEfetivo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Adiamentos = table.Column<int>(type: "int", nullable: false),
                    Atrasado = table.Column<bool>(type: "bit", nullable: false),
                    FornecedorNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    QuantidadePedida = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    QuantidadeRecebida = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    QuantidadePendente = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    EmAberto = table.Column<bool>(type: "bit", nullable: false),
                    VistoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_PedidosGNesisItens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PedidosGNesisItens_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PedidosGNesisItens_ObraId_EmAberto",
                table: "PedidosGNesisItens",
                columns: new[] { "ObraId", "EmAberto" });

            migrationBuilder.CreateIndex(
                name: "IX_PedidosGNesisItens_PedidoCodigo_ItemExternoId",
                table: "PedidosGNesisItens",
                columns: new[] { "PedidoCodigo", "ItemExternoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PedidosGNesisItens");
        }
    }
}
