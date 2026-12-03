using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarVinculoCapaceteFuncao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VinculosCapaceteFuncao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FuncaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CatalogoEpiId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decisao = table.Column<int>(type: "int", nullable: false),
                    DecididoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_VinculosCapaceteFuncao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VinculosCapaceteFuncao_CatalogoEpis_CatalogoEpiId",
                        column: x => x.CatalogoEpiId,
                        principalTable: "CatalogoEpis",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VinculosCapaceteFuncao_Funcoes_FuncaoId",
                        column: x => x.FuncaoId,
                        principalTable: "Funcoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VinculosCapaceteFuncao_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VinculosCapaceteFuncao_CatalogoEpiId",
                table: "VinculosCapaceteFuncao",
                column: "CatalogoEpiId");

            migrationBuilder.CreateIndex(
                name: "IX_VinculosCapaceteFuncao_FuncaoId",
                table: "VinculosCapaceteFuncao",
                column: "FuncaoId");

            migrationBuilder.CreateIndex(
                name: "IX_VinculosCapaceteFuncao_ObraId_FuncaoId_CatalogoEpiId",
                table: "VinculosCapaceteFuncao",
                columns: new[] { "ObraId", "FuncaoId", "CatalogoEpiId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VinculosCapaceteFuncao");
        }
    }
}
