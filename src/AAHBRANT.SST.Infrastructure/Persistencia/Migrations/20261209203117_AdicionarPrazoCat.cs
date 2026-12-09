using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarPrazoCat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CatRegistradaPorUsuarioId",
                table: "Acidentes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DataEmissaoCat",
                table: "Acidentes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoAtrasoCat",
                table: "Acidentes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TipoCat",
                table: "Acidentes",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AcidentesCatComprovantes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcidenteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Conteudo = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NomeArquivo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_AcidentesCatComprovantes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AcidentesCatComprovantes_Acidentes_AcidenteId",
                        column: x => x.AcidenteId,
                        principalTable: "Acidentes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AcidentesCatComprovantes_AcidenteId",
                table: "AcidentesCatComprovantes",
                column: "AcidenteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AcidentesCatComprovantes");

            migrationBuilder.DropColumn(
                name: "CatRegistradaPorUsuarioId",
                table: "Acidentes");

            migrationBuilder.DropColumn(
                name: "DataEmissaoCat",
                table: "Acidentes");

            migrationBuilder.DropColumn(
                name: "MotivoAtrasoCat",
                table: "Acidentes");

            migrationBuilder.DropColumn(
                name: "TipoCat",
                table: "Acidentes");
        }
    }
}
