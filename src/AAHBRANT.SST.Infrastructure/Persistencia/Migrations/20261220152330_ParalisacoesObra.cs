using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ParalisacoesObra : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ParalisacoesObra",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataInicio = table.Column<DateTime>(type: "date", nullable: false),
                    DataRetornoPrevista = table.Column<DateTime>(type: "date", nullable: true),
                    RetomarAutomaticamente = table.Column<bool>(type: "bit", nullable: false),
                    DataRetorno = table.Column<DateTime>(type: "date", nullable: true),
                    Motivo = table.Column<int>(type: "int", nullable: false),
                    Observacao = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StatusAnterior = table.Column<int>(type: "int", nullable: false),
                    RegistradaPorNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RetomadaPorNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RetomadaEmUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RetomadaAutomaticamente = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_ParalisacoesObra", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ParalisacoesObra_Obras_ObraId",
                        column: x => x.ObraId,
                        principalTable: "Obras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParalisacoesObra_ObraId_Aberta",
                table: "ParalisacoesObra",
                column: "ObraId",
                unique: true,
                filter: "[DataRetorno] IS NULL AND [Ativo] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ParalisacoesObra_ObraId_DataInicio",
                table: "ParalisacoesObra",
                columns: new[] { "ObraId", "DataInicio" });

            // Backfill: obra já paralisada (Status = 3) ganha um período aberto, com data aproximada (última
            // alteração da obra). Motivo Outro (6), volta para Em andamento (2) ao retomar.
            migrationBuilder.Sql(@"
INSERT INTO [ParalisacoesObra]
    ([Id], [ObraId], [DataInicio], [DataRetornoPrevista], [RetomarAutomaticamente], [DataRetorno], [Motivo], [Observacao],
     [StatusAnterior], [RegistradaPorNome], [RetomadaPorNome], [RetomadaEmUtc], [RetomadaAutomaticamente],
     [CreatedAtUtc], [CreatedBy], [UpdatedAtUtc], [UpdatedBy], [Origem], [Ativo])
SELECT NEWID(), o.[Id], CAST(COALESCE(o.[UpdatedAtUtc], o.[CreatedAtUtc]) AS date), NULL, 0, NULL, 6,
    N'Criado automaticamente na atualização: a obra já estava paralisada. Confira a data de início.',
    2, N'Sistema', NULL, NULL, 0,
    SYSUTCDATETIME(), NULL, NULL, NULL, 0, 1
FROM [Obras] o
WHERE o.[Ativo] = 1 AND o.[Status] = 3
    AND NOT EXISTS (SELECT 1 FROM [ParalisacoesObra] p WHERE p.[ObraId] = o.[Id] AND p.[DataRetorno] IS NULL AND p.[Ativo] = 1);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ParalisacoesObra");
        }
    }
}
