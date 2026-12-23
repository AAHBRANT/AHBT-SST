using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Queries;

public record ObterInspecaoDetalheQuery(Guid Id) : IRequest<InspecaoDetalheDto?>;

public class ObterInspecaoDetalheQueryHandler : IRequestHandler<ObterInspecaoDetalheQuery, InspecaoDetalheDto?>
{
    private readonly IAppDbContext _db;

    public ObterInspecaoDetalheQueryHandler(IAppDbContext db) => _db = db;

    public async Task<InspecaoDetalheDto?> Handle(ObterInspecaoDetalheQuery request, CancellationToken ct)
    {
        // Obra continua no Include de propósito: o filtro global dela é o escopo RBAC por obra
        // (SstDbContext), e quem não tem acesso à obra deve receber 404.
        var inspecao = await _db.Inspecoes
            .Include(i => i.Obra)
            .Include(i => i.Atividade)
            .FirstOrDefaultAsync(i => i.Id == request.Id, ct);
        if (inspecao is null) return null;

        // Checklist e responsável vêm à parte, ignorando o filtro de soft delete: nova versão do
        // checklist (CriarNovaVersaoChecklistModelo) desativa a anterior, e um Include aqui virava
        // inner join que sumia com a inspeção inteira ("Not Found" ao continuar — bug 24/09/2026).
        var checklist = await _db.ChecklistModelos.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == inspecao.ChecklistModeloId, ct);
        // Veículo também sai à parte e ignora o filtro: veículo excluído (soft delete) não pode
        // derrubar a inspeção histórica dele.
        var veiculo = inspecao.VeiculoId is null ? null : await _db.Veiculos.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.Id == inspecao.VeiculoId, ct);
        // Mesma razão do veículo: item/tema excluídos (soft delete) não podem derrubar a inspeção histórica.
        var itemTema = inspecao.ItemInspecionavelId is null ? null : await _db.ItensInspecionaveis.IgnoreQueryFilters()
            .Where(i => i.Id == inspecao.ItemInspecionavelId)
            .Select(i => new { i.Identificacao, i.Setor, i.Local, i.TemaInspecaoId, TemaNome = i.TemaInspecao != null ? i.TemaInspecao.Nome : null })
            .FirstOrDefaultAsync(ct);
        var responsavelNome = await _db.Usuarios.IgnoreQueryFilters()
            .Where(u => u.Id == inspecao.ResponsavelUsuarioId)
            .Select(u => u.Nome)
            .FirstOrDefaultAsync(ct);

        var respostas = await _db.InspecaoItemRespostas.IgnoreQueryFilters()
            .Where(r => r.InspecaoId == inspecao.Id && r.Ativo)
            .Include(r => r.ChecklistModeloItem)
            .Include(r => r.ResponsavelUsuario)
            .ToListAsync(ct);

        var respostasOrdenadas = respostas.OrderBy(r => r.ChecklistModeloItem?.Ordem ?? 0).ToList();

        var idsRespostas = respostasOrdenadas.Select(r => r.Id).ToList();
        // Dictionary<Guid, Guid?> (não Dictionary<Guid, Guid>) é proposital: GetValueOrDefault abaixo
        // precisa devolver null pra quem não tem Não Conformidade gerada — com Guid não-nullable ele
        // devolveria Guid.Empty, uma string de GUID zerada só que "verdadeira" no front (o botão
        // "Ver ocorrência" aparecia em vez de "Gerar ocorrência", apontando pra um Id inexistente).
        var ncPorResposta = await _db.NaoConformidades
            .Where(n => n.InspecaoItemRespostaId != null && idsRespostas.Contains(n.InspecaoItemRespostaId!.Value))
            .ToDictionaryAsync(n => n.InspecaoItemRespostaId!.Value, n => (Guid?)n.Id, ct);

        // Só metadados — os bytes das fotos extras são baixados um a um pelo endpoint próprio.
        var fotosAdicionais = (await _db.InspecaoItemFotosAdicionais
                .Where(f => idsRespostas.Contains(f.InspecaoItemRespostaId))
                .Select(f => new { f.Id, f.InspecaoItemRespostaId, f.Ordem, f.FotoMetadadosJson })
                .ToListAsync(ct))
            .ToLookup(f => f.InspecaoItemRespostaId);

        return new InspecaoDetalheDto
        {
            Inspecao = new InspecaoDto
            {
                Id = inspecao.Id,
                NumeroDocumento = inspecao.NumeroDocumento,
                TipoInspecao = inspecao.TipoInspecao,
                ObraId = inspecao.ObraId,
                ObraNome = inspecao.Obra?.Nome ?? string.Empty,
                AtividadeId = inspecao.AtividadeId,
                AtividadeNome = inspecao.Atividade?.Nome,
                VeiculoId = inspecao.VeiculoId,
                VeiculoTipo = veiculo?.Tipo,
                VeiculoPlacaPrefixo = veiculo?.PlacaPrefixo,
                VeiculoMarcaModelo = veiculo?.MarcaModelo,
                VeiculoEmpresa = veiculo?.Empresa,
                ItemInspecionavelId = inspecao.ItemInspecionavelId,
                ItemInspecionavelIdentificacao = itemTema is null ? null : Temas.LocalItem.Rotulo(itemTema.Identificacao, itemTema.Setor, itemTema.Local),
                TemaInspecaoId = itemTema?.TemaInspecaoId,
                TemaInspecaoNome = itemTema?.TemaNome,
                ChecklistModeloId = inspecao.ChecklistModeloId,
                ChecklistModeloNome = checklist?.Nome ?? string.Empty,
                ChecklistModeloVersao = checklist?.Versao ?? 0,
                Data = inspecao.Data,
                ResponsavelUsuarioId = inspecao.ResponsavelUsuarioId,
                ResponsavelUsuarioNome = responsavelNome ?? string.Empty,
                Status = inspecao.Status,
                TotalItens = respostasOrdenadas.Count(r => r.Ativo),
                ItensRespondidos = respostasOrdenadas.Count(r => r.Ativo && r.StatusItem != null),
                ItensNaoConformes = respostasOrdenadas.Count(r => r.Ativo && r.StatusItem == StatusItemChecklist.NaoConforme)
            },
            Respostas = respostasOrdenadas.Select(r => new InspecaoItemRespostaDto
            {
                VersaoResposta = r.RowVersion is null ? null : Convert.ToBase64String(r.RowVersion),
                Id = r.Id,
                InspecaoId = r.InspecaoId,
                ChecklistModeloItemId = r.ChecklistModeloItemId,
                Ordem = r.ChecklistModeloItem?.Ordem ?? 0,
                Descricao = r.DescricaoPersonalizada ?? r.ChecklistModeloItem?.Descricao ?? string.Empty,
                Secao = r.ChecklistModeloItem?.Secao,
                ExigeFotografia = r.ChecklistModeloItem?.ExigeFotografia ?? false,
                ExigeResponsavel = r.ChecklistModeloItem?.ExigeResponsavel ?? false,
                ExigePrazo = r.ChecklistModeloItem?.ExigePrazo ?? false,
                StatusItem = r.StatusItem,
                Observacao = r.Observacao,
                Local = r.Local,
                PlanoDeAcao = r.PlanoDeAcao,
                ResponsavelUsuarioId = r.ResponsavelUsuarioId,
                ResponsavelUsuarioNome = r.ResponsavelUsuario?.Nome,
                Prazo = r.Prazo,
                DadosFoto = AAHBRANT.SST.Application.Common.DadosCapturaFoto.Ler(r.FotoMetadadosJson),
                DadosFotoDepois = AAHBRANT.SST.Application.Common.DadosCapturaFoto.Ler(r.FotoDepoisMetadadosJson),
                TemFoto = r.FotoConteudo.Length > 0,
                TemFotoDepois = r.FotoDepoisConteudo != null && r.FotoDepoisConteudo.Length > 0,
                NaoConformidadeId = ncPorResposta.GetValueOrDefault(r.Id),
                FotosAdicionais = fotosAdicionais[r.Id].OrderBy(f => f.Ordem).Select(f => new InspecaoFotoAdicionalDto
                {
                    Id = f.Id,
                    Ordem = f.Ordem,
                    DadosFoto = AAHBRANT.SST.Application.Common.DadosCapturaFoto.Ler(f.FotoMetadadosJson)
                }).ToList()
            }).ToList()
        };
    }
}
