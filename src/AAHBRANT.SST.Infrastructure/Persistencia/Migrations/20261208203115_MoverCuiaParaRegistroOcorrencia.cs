using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <summary>
    /// Move a ocorrência do ciclista no entorno da obra Cuiá (16/11/2026) para o tipo
    /// "Registro de ocorrência" (8): sai dos indicadores e do contador de dias sem acidente,
    /// volta para Registrado, cancela as assinaturas antigas (o histórico de signatários fica)
    /// e converte as ações corretivas em restabelecimento. Só age se o registro existir e
    /// ainda for do tipo 1 — nos outros ambientes não faz nada.
    /// Também preenche a evidência de DDS das ações já resolvidas por DDS aplicado.
    /// </summary>
    public partial class MoverCuiaParaRegistroOcorrencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DECLARE @id uniqueidentifier = '163cc982-54fc-41d9-a4f6-d0a6eb56c161';
IF EXISTS (SELECT 1 FROM Acidentes WHERE Id = @id AND Tipo = 1)
BEGIN
    UPDATE Acidentes SET Tipo = 8, Status = 1, Gravidade = 1, DiasDebitados = 0,
        HouveAfastamento = 0, DiasAfastamento = NULL, NumeroCat = NULL,
        DataConclusaoInvestigacao = NULL, UpdatedAtUtc = SYSUTCDATETIME()
    WHERE Id = @id;

    IF NOT EXISTS (SELECT 1 FROM AcidentesPessoasExternas WHERE AcidenteId = @id AND Ativo = 1)
        INSERT INTO AcidentesPessoasExternas (Id, AcidenteId, Nome, Vinculo, Resultado, Lesao, Ativo, Origem, CreatedAtUtc)
        VALUES (NEWID(), @id, N'Severino Joaquim do Nascimento', 3, 3, N'Traumatismo craniano', 1, 0, SYSUTCDATETIME());

    UPDATE DocumentosAssinatura SET Status = 3, UpdatedAtUtc = SYSUTCDATETIME()
    WHERE EntidadeTipo = 'Acidente' AND EntidadeId = @id AND Status <> 3;

    UPDATE AcoesPlano SET Tipo = 4, UpdatedAtUtc = SYSUTCDATETIME()
    WHERE OrigemTipo = 'Acidente' AND OrigemId = @id AND Tipo = 1;
END;

UPDATE a SET a.EvidenciaDdsId = t.DdsId
FROM AcoesPlano a
JOIN TemasDdsAgendados t ON t.AcaoPlanoId = a.Id
WHERE a.EvidenciaDdsId IS NULL AND t.DdsId IS NOT NULL AND t.AplicadoEm IS NOT NULL;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
