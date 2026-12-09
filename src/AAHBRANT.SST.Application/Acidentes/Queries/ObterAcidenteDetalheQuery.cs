using AAHBRANT.SST.Application.AcoesPlano;
using AAHBRANT.SST.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Acidentes.Queries;

// Agrega Acidente + AcaoPlano vinculados via query (padrão já usado em NaoConformidadeDetalheDto) —
// sem tabela de junção redundante.
public record ObterAcidenteDetalheQuery(Guid Id) : IRequest<AcidenteDetalheDto>;

public class ObterAcidenteDetalheQueryHandler : IRequestHandler<ObterAcidenteDetalheQuery, AcidenteDetalheDto>
{
    private readonly IAppDbContext _db;

    public ObterAcidenteDetalheQueryHandler(IAppDbContext db) => _db = db;

    public async Task<AcidenteDetalheDto> Handle(ObterAcidenteDetalheQuery request, CancellationToken ct)
    {
        var acidente = await _db.Acidentes
            .Include(a => a.Obra)
            .Include(a => a.Trabalhador)
            .Include(a => a.Atividade)
            .Where(a => a.Id == request.Id)
            .Select(a => new AcidenteDto
            {
                Id = a.Id,
                Tipo = a.Tipo,
                ObraId = a.ObraId,
                ObraNome = a.Obra != null ? a.Obra.Nome : null,
                TrabalhadorId = a.TrabalhadorId,
                TrabalhadorNome = a.Trabalhador != null ? a.Trabalhador.Nome : null,
                AtividadeId = a.AtividadeId,
                AtividadeNome = a.Atividade != null ? a.Atividade.Nome : null,
                Local = a.Local,
                Data = a.Data,
                Hora = a.Hora,
                Descricao = a.Descricao,
                Lesao = a.Lesao,
                RegioesCorpo = RegioesCorpoAcidente.Ler(a.RegioesCorpo),
                Consequencia = a.Consequencia,
                Atendimento = a.Atendimento,
                HouveAfastamento = a.HouveAfastamento,
                DiasAfastamento = a.DiasAfastamento,
                NumeroCat = a.NumeroCat,
                Gravidade = a.Gravidade,
                DiasDebitados = a.DiasDebitados,
                MetodologiaInvestigacao = a.MetodologiaInvestigacao,
                Causas = a.Causas,
                Status = a.Status,
                DataConclusaoInvestigacao = a.DataConclusaoInvestigacao,
                ConclusaoInvestigacao = a.ConclusaoInvestigacao,
                LaudoObservacao = a.LaudoObservacao,
                AguardandoLaudoDesde = a.AguardandoLaudoDesde,
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException($"Acidente {request.Id} não encontrado.");

        var envolvidos = await AcidenteEnvolvidosSync.CarregarAsync(_db, new[] { request.Id }, ct);
        acidente.Envolvidos = envolvidos.GetValueOrDefault(request.Id) ?? new();
        var testemunhas = await AcidenteEnvolvidosSync.CarregarTestemunhasAsync(_db, new[] { request.Id }, ct);
        acidente.Testemunhas = testemunhas.GetValueOrDefault(request.Id) ?? new();
        var criadoEm = await _db.Acidentes.Where(a => a.Id == request.Id).Select(a => a.CreatedAtUtc).FirstAsync(ct);
        acidente.ExigeTresFotos = Commands.AvancarStatusAcidenteCommandHandler.ExigeTresFotos(acidente.Tipo, criadoEm);
        // CPF/telefone da pessoa externa saem sempre mascarados (ver AcidentePessoaExternaDto).
        var pessoasExternas = await AcidentePessoasExternasSync.CarregarAsync(_db, new[] { request.Id }, ct);
        acidente.PessoasExternas = pessoasExternas.GetValueOrDefault(request.Id) ?? new();
        var providenciasJson = await _db.Acidentes.Where(a => a.Id == request.Id)
            .Select(a => a.ProvidenciasObitoJson).FirstOrDefaultAsync(ct);
        acidente.ProvidenciasObito = ProvidenciasObitoAcidente.Ler(providenciasJson);
        await PrazoCatAcidente.PreencherAsync(_db, new[] { acidente }, ct);

        // Recupera conclusões automáticas que ainda não rodaram (ex.: entrega de EPI assinada, que não
        // tem gancho próprio) — idempotente; só grava quando há o que concluir.
        await AcoesPlano.ResolucaoVinculadaAcaoPlano.ConcluirAtendidasAsync(_db, new[] { request.Id }, ct);

        var acoesPlano = await _db.AcoesPlano
            .Where(a => a.OrigemTipo == nameof(Domain.Entidades.Acidente) && a.OrigemId == request.Id)
            .Include(a => a.ResponsavelUsuario)
            .Include(a => a.ValidadoPorUsuario)
            .Include(a => a.ConcluidoPorUsuario)
            // Plano de ação lido por urgência: Crítica primeiro, depois o prazo mais próximo.
            .OrderBy(a => a.Prioridade)
            .ThenBy(a => a.Prazo)
            .Select(a => new AcaoPlanoDto
            {
                Id = a.Id,
                OrigemTipo = a.OrigemTipo,
                OrigemId = a.OrigemId,
                Tipo = a.Tipo,
                Descricao = a.Descricao,
                Fundamentacao = a.Fundamentacao,
                ResponsavelUsuarioId = a.ResponsavelUsuarioId,
                ResponsavelUsuarioNome = a.ResponsavelUsuario != null ? a.ResponsavelUsuario.Nome : null,
                Prioridade = a.Prioridade,
                Prazo = a.Prazo,
                Status = a.Status,
                DataConclusao = a.DataConclusao,
                DataValidacao = a.DataValidacao,
                ValidadoPorUsuarioId = a.ValidadoPorUsuarioId,
                ValidadoPorUsuarioNome = a.ValidadoPorUsuario != null ? a.ValidadoPorUsuario.Nome : null,
                ConcluidoPorUsuarioNome = a.ConcluidoPorUsuario != null ? a.ConcluidoPorUsuario.Nome : null,
                DescricaoConclusao = a.DescricaoConclusao,
                TipoResolucao = a.TipoResolucao,
                ResolucaoCursoTreinamentoId = a.ResolucaoCursoTreinamentoId,
                ResolucaoTipoInspecao = a.ResolucaoTipoInspecao,
                ResolucaoTemaInspecaoId = a.ResolucaoTemaInspecaoId,
                ResolucaoCatalogoEpiId = a.ResolucaoCatalogoEpiId,
                EvidenciaInspecaoId = a.EvidenciaInspecaoId,
                EvidenciaDdsId = a.EvidenciaDdsId,
            })
            .ToListAsync(ct);
        await AcoesPlano.EvidenciaAcaoPlano.PreencherResumosAsync(_db, acoesPlano, ct);

        var automaticas = await AcoesPlano.Commands.ResolucaoAutomaticaAcaoPlano.CarregarAsync(_db, acoesPlano.Select(a => a.Id).ToList(), ct);
        foreach (var acao in acoesPlano)
        {
            if (!automaticas.TryGetValue(acao.Id, out var resolucao)) continue;
            acao.TipoResolucaoAutomatica = resolucao.Tipo;
            acao.ResolucaoAutomatica = resolucao.Texto;
            acao.RotuloAguardando = resolucao.Tipo == "Dds" ? "Aguardando DDS" : "Aguardando reunião";
        }

        var vinculadas = await AcoesPlano.ResolucaoVinculadaAcaoPlano.AvaliarAsync(_db, new[] { request.Id }, ct);
        foreach (var acao in acoesPlano)
        {
            if (!vinculadas.TryGetValue(acao.Id, out var avaliacao)) continue;
            acao.TipoResolucaoAutomatica = acao.TipoResolucao.ToString();
            acao.ResolucaoAutomatica = avaliacao.Texto;
            acao.RotuloAguardando = avaliacao.Aguardando;
            acao.ProgressoResolucao = avaliacao.Progresso;
        }

        var fotos = await _db.AcidentesFotos.Where(f => f.AcidenteId == request.Id).OrderBy(f => f.Ordem).ToListAsync(ct);

        var reuniao = await _db.ReunioesAnaliseOcorrencia
            .Where(r => r.AcidenteId == request.Id)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new { r.Inicio, r.Fim, r.Participantes, r.Situacao, r.LinkTeams, r.MotivoFalha, r.RealizadaEm, r.Presentes, r.Ata })
            .FirstOrDefaultAsync(ct);

        var documentoAssinaturaId = await _db.DocumentosAssinatura
            .Where(d => d.EntidadeTipo == nameof(Acidente) && d.EntidadeId == request.Id
                && d.Status != StatusDocumentoAssinatura.Cancelado)
            .OrderByDescending(d => d.Status == StatusDocumentoAssinatura.EmAndamento)
            .Select(d => (Guid?)d.Id)
            .FirstOrDefaultAsync(ct);
        var assinaturas = documentoAssinaturaId is { } docId
            ? await AssinaturasOcorrencia.ObterAsync(_db, docId, ct)
            : new AssinaturasOcorrencia.Situacao(false, false);

        return new AcidenteDetalheDto
        {
            AssinaturaTecnicoFeita = assinaturas.TecnicoAssinou,
            AssinaturaEngenheiroFeita = assinaturas.EngenheiroAssinou,
            Reuniao = reuniao is null
                ? null
                : new ReuniaoAnaliseDto(reuniao.Inicio, reuniao.Fim,
                    reuniao.Participantes.Split('\n', StringSplitOptions.RemoveEmptyEntries),
                    reuniao.Situacao, reuniao.LinkTeams, reuniao.MotivoFalha,
                    reuniao.RealizadaEm,
                    (reuniao.Presentes ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries),
                    reuniao.Ata),
            Acidente = acidente,
            Fotos = fotos.Select(f => new AcidenteFotoDto { Id = f.Id, Ordem = f.Ordem, DadosFoto = AAHBRANT.SST.Application.Common.DadosCapturaFoto.Ler(f.FotoMetadadosJson) }).ToList(),
            AcoesPlano = acoesPlano,
        };
    }
}
