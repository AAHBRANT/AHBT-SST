using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Asos;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Application.EntregasEpi;
using AAHBRANT.SST.Application.Treinamentos;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

namespace AAHBRANT.SST.Application.Trabalhadores.Queries;

// Perfil de Vida do Trabalhador — endpoint agregador que consolida em uma única chamada tudo que hoje
// está espalhado em abas com fetch próprio (ASO/Treinamentos/EPI), mais as seções novas (Riscos,
// Ocorrências, Cofre de Assinaturas). As sub-listas reaproveitam exatamente as mesmas projeções de
// ListarAsosQuery/ListarTreinamentosQuery/ListarEntregasEpiQuery — não chamamos essas queries via
// IMediator (não é usado dentro de handlers da Application neste projeto), então replicamos a
// projeção aqui, contra o mesmo IAppDbContext, com awaits sequenciais (mesmo DbContext).
public record PerfilCompletoTrabalhadorDto(
    Guid Id,
    string Nome,
    string Matricula,
    string Cpf,
    string? Rg,
    Guid ObraId,
    string ObraNome,
    Guid FuncaoId,
    string FuncaoNome,
    TipoVinculo Vinculo,
    DateTime DataAdmissao,
    bool TemFoto,
    bool TemBiometria,
    byte[]? ObraLogoConteudo,
    string StatusAptidao,
    List<AsoDto> Asos,
    List<EntregaEpiDto> EpisAtivos,
    List<FrequenciaTrocaEpiDto> FrequenciaTrocas,
    List<TreinamentoDto> Treinamentos,
    AssiduidadeDdsDto AssiduidadeDds,
    List<RiscoExpostoDto> Riscos,
    List<OcorrenciaDto> Ocorrencias,
    List<AssinaturaPerfilDto> Assinaturas,
    int TrocasNoAno,
    List<MotivoTrocaEpiDto> MotivosTroca,
    Guid? EmpresaId,
    string? EmpresaRazaoSocial,
    Guid? ContratoId,
    string? NumeroContrato,
    // CBO do colaborador (G-RH) ou, se vazio, o da função (08/12/2026).
    string? Cbo = null);

public record FrequenciaTrocaEpiDto(Guid CatalogoEpiId, string CatalogoEpiNome, int QuantidadeTrocas);

// Dashboard do Trabalhador (pedido do usuário, 03/09) — "troca" é entrega com MotivoTipo diferente
// de Inicial (reposição por dano/extravio/vencimento/troca de função), no ano corrente. Não usa
// FrequenciaTrocaEpi (que conta TODAS as entregas por item de catálogo, incluindo a inicial).
public record MotivoTrocaEpiDto(MotivoEntregaEpi Motivo, int Quantidade);

public record AssiduidadeDdsDto(int TotalRealizados, int TotalParticipados);

public record RiscoExpostoDto(
    Guid RiscoId,
    string PerigoNome,
    string AtividadeNome,
    string? Ambiente,
    string? Exposicao,
    string? Consequencia,
    int Probabilidade,
    int Severidade,
    NivelRisco NivelRisco,
    string? ControlesExistentes,
    string? ControlesAdicionais,
    StatusControleRisco Status);

public record OcorrenciaDto(
    Guid Id,
    TipoOcorrencia Tipo,
    DateTime Data,
    string Local,
    string Descricao,
    GravidadeAcidente Gravidade,
    bool HouveAfastamento,
    int? DiasAfastamento,
    StatusAcidente Status,
    // Testemunha: a aba do perfil mostra o papel; Envolvido é o padrão (registros anteriores).
    PapelEnvolvido Papel = PapelEnvolvido.Envolvido);

public record AssinaturaPerfilDto(
    Guid SignatarioId,
    Guid DocumentoAssinaturaId,
    string EntidadeTipo,
    Guid EntidadeId,
    MetodoAutenticacaoAssinatura Metodo,
    DateTime AssinadoEm,
    string? IpAddress,
    bool TemPdf,
    bool TemFotoEvidencia,
    string? FotoEvidenciaHash,
    [property: JsonIgnore] byte[]? FotoEvidenciaConteudo,
    [property: JsonIgnore] string? FotoEvidenciaContentType);

public record ObterPerfilCompletoTrabalhadorQuery(Guid Id) : IRequest<PerfilCompletoTrabalhadorDto?>;

public class ObterPerfilCompletoTrabalhadorQueryHandler : IRequestHandler<ObterPerfilCompletoTrabalhadorQuery, PerfilCompletoTrabalhadorDto?>
{
    private readonly IAppDbContext _db;
    private readonly IPermissaoUsuarioAtual? _permissoes;

    public ObterPerfilCompletoTrabalhadorQueryHandler(IAppDbContext db, IPermissaoUsuarioAtual? permissoes = null)
    {
        _db = db;
        _permissoes = permissoes;
    }

    public async Task<PerfilCompletoTrabalhadorDto?> Handle(ObterPerfilCompletoTrabalhadorQuery request, CancellationToken ct)
    {
        // Obra e Funcao têm HasQueryFilter(Ativo) — projetar t.Obra!.Nome/t.Funcao!.Nome direto
        // dentro do Select do Trabalhador aplica esses filtros ao join implícito e, se a obra ou a
        // função do trabalhador tiver sido desativada, a linha inteira some do resultado (o
        // trabalhador em si continua ativo, mas a query volta null → 404 no perfil). Corrigido
        // (31/08) buscando Obra/Funcao à parte, com IgnoreQueryFilters(): o perfil de um
        // trabalhador precisa abrir mesmo que a obra/função dele tenha sido desativada depois.
        var trabalhador = await _db.Trabalhadores
            .Where(t => t.Id == request.Id)
            .Select(t => new
            {
                t.Id,
                t.Nome,
                t.Matricula,
                t.Cpf,
                t.Rg,
                t.CboCodigo,
                t.ObraId,
                t.FuncaoId,
                t.Vinculo,
                t.DataAdmissao,
                t.EmpresaId,
                t.ContratoId,
                TemFoto = t.FotoConteudo != null,
                TemBiometria = _db.TemplatesBiometricoFutronic.Any(tb => tb.TrabalhadorId == t.Id),
            })
            .FirstOrDefaultAsync(ct);

        if (trabalhador is null)
            return null;

        var obra = await _db.Obras.IgnoreQueryFilters()
            .Where(o => o.Id == trabalhador.ObraId)
            .Select(o => new { o.Nome, o.LogoConteudo })
            .FirstOrDefaultAsync(ct);
        var funcaoDados = await _db.Funcoes.IgnoreQueryFilters()
            .Where(f => f.Id == trabalhador.FuncaoId)
            .Select(f => new { f.Nome, f.CboCodigo })
            .FirstOrDefaultAsync(ct);
        var funcaoNome = funcaoDados?.Nome;
        var cbo = AAHBRANT.SST.Application.Cbo.CboDoTrabalhador.Resolver(trabalhador.CboCodigo, funcaoDados?.CboCodigo);

        // Empresa/Contrato só existem para Terceirizado — mesmo motivo do IgnoreQueryFilters() acima
        // para Obra/Funcao: a empresa/contrato pode ter sido inativada depois, o perfil ainda deve abrir.
        string? empresaRazaoSocial = null;
        string? numeroContrato = null;
        if (trabalhador.EmpresaId is not null)
        {
            empresaRazaoSocial = await _db.Empresas.IgnoreQueryFilters()
                .Where(e => e.Id == trabalhador.EmpresaId)
                .Select(e => e.RazaoSocial)
                .FirstOrDefaultAsync(ct);
            numeroContrato = await _db.Contratos.IgnoreQueryFilters()
                .Where(c => c.Id == trabalhador.ContratoId)
                .Select(c => c.NumeroContrato)
                .FirstOrDefaultAsync(ct);
        }

        var asos = await _db.Asos
            .Where(a => a.TrabalhadorId == request.Id)
            .Select(a => new AsoDto
            {
                Id = a.Id,
                TrabalhadorId = a.TrabalhadorId,
                Tipo = a.Tipo,
                DataExame = a.DataExame,
                DataValidade = a.DataValidade,
                ResultadoStatus = a.ResultadoStatus,
                MedicoNome = a.MedicoNome,
                MedicoCrm = a.MedicoCrm,
                ObservacoesClinicas = a.ObservacoesClinicas
            })
            .ToListAsync(ct);

        // LGPD (10/12/2026): conteúdo clínico do ASO e CPF/RG completos só para quem tem aso:ver_clinico
        // na obra do trabalhador; os demais veem o status do ASO e os documentos mascarados.
        var podeVerDadoSensivel = await AsoClinico.PodeVerAsync(_permissoes, trabalhador.ObraId, ct);
        if (!podeVerDadoSensivel)
            foreach (var aso in asos) aso.ObservacoesClinicas = null;

        // ASO vigente (regra única, ver AsoVigente): o do exame mais recente. Ele vem primeiro na lista, e é o que
        // o PDF de fiscalização imprime; os demais são histórico superado.
        AsoVigente.Marcar(asos);
        asos = asos.OrderBy(a => AsoVigente.Resumo(a), AsoVigente.Comparador).ToList();
        var vigente = asos.Count == 0 ? (AsoResumo?)null : AsoVigente.Resumo(asos[0]);
        var statusAptidao = AsoVigente.RotuloAptidao(vigente, FusoBrasilia.Hoje());

        var entregasEpi = await _db.EntregasEpi
            .Where(x => x.TrabalhadorId == request.Id)
            .OrderByDescending(x => x.DataEntrega)
            .Select(x => new EntregaEpiDto(
                x.Id,
                x.TrabalhadorId,
                x.CatalogoEpiId,
                x.DataEntrega,
                x.DataDevolucao,
                x.DataValidade,
                x.Quantidade,
                x.QuantidadeDevolucao,
                x.VistoConsorcioResponsavel,
                x.Motivo,
                x.Observacoes,
                x.MotivoTipo,
                x.NumeroListaPresencaNr6,
                x.DataTreinamentoNr6))
            .ToListAsync(ct);

        var episAtivos = entregasEpi.Where(e => e.DataDevolucao is null).ToList();

        // GroupBy com a chave derivada de uma navegação (CatalogoEpi!.Nome) combinado com Select
        // construindo o record via construtor posicional não é traduzível pelo EF Core aqui — separamos
        // em duas consultas simples (contagem por CatalogoEpiId, depois nomes) e juntamos em memória.
        var contagemPorCatalogoEpi = await _db.EntregasEpi
            .Where(x => x.TrabalhadorId == request.Id)
            .GroupBy(x => x.CatalogoEpiId)
            .Select(g => new { CatalogoEpiId = g.Key, Quantidade = g.Count() })
            .ToListAsync(ct);

        var catalogoEpiIds = contagemPorCatalogoEpi.Select(c => c.CatalogoEpiId).ToList();
        var nomesCatalogoEpi = await _db.CatalogoEpis
            .Where(c => catalogoEpiIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Nome, ct);

        var frequenciaTrocas = contagemPorCatalogoEpi
            .Select(c => new FrequenciaTrocaEpiDto(c.CatalogoEpiId, nomesCatalogoEpi.GetValueOrDefault(c.CatalogoEpiId, "—"), c.Quantidade))
            .OrderByDescending(f => f.QuantidadeTrocas)
            .ToList();

        // Dashboard do Trabalhador — trocas no ano corrente, agrupadas por motivo (Dano/Extravio/
        // Vencimento/TrocaDeFuncao), a partir do histórico completo de entregas (não só as ativas).
        var anoAtual = DateTime.UtcNow.Year;
        var trocasDoAno = entregasEpi
            .Where(e => e.MotivoTipo != null && e.MotivoTipo != MotivoEntregaEpi.Inicial && e.DataEntrega.Year == anoAtual)
            .ToList();
        var motivosTroca = trocasDoAno
            .GroupBy(e => e.MotivoTipo!.Value)
            .Select(g => new MotivoTrocaEpiDto(g.Key, g.Count()))
            .OrderByDescending(m => m.Quantidade)
            .ToList();

        var treinamentos = await _db.Treinamentos
            .Where(x => x.TrabalhadorId == request.Id)
            .OrderByDescending(x => x.DataValidade)
            .Select(x => new TreinamentoDto(
                x.Id,
                x.TrabalhadorId,
                x.CursoTreinamentoId,
                x.DataRealizacao,
                x.DataValidade,
                x.CargaHorariaRealizada,
                x.InstituicaoInstrutor,
                x.NumeroCertificado,
                x.Local,
                x.InstrutorRegistroProfissional,
                x.SessaoTreinamentoId,
                x.OrigemCertificado,
                _db.ArquivosCertificadoTreinamento.Any(a => a.TreinamentoId == x.Id)))
            .ToListAsync(ct);

        var totalDdsRealizados = await _db.Dds
            .CountAsync(d => d.ObraId == trabalhador.ObraId && d.Data >= trabalhador.DataAdmissao, ct);
        var totalDdsParticipados = await _db.DdsParticipantes
            .CountAsync(p => p.TrabalhadorId == request.Id
                && p.Dds!.ObraId == trabalhador.ObraId
                && p.Dds.Data >= trabalhador.DataAdmissao, ct);

        var riscos = await _db.RiscoTrabalhadorExpostos
            .Where(r => r.TrabalhadorId == request.Id)
            .Select(r => new RiscoExpostoDto(
                r.RiscoId,
                r.Risco!.Perigo!.Nome,
                r.Risco.Atividade!.Nome,
                r.Risco.Ambiente,
                r.Risco.Exposicao,
                r.Risco.Consequencia,
                r.Risco.Probabilidade,
                r.Risco.Severidade,
                r.Risco.NivelRisco,
                r.Risco.ControlesExistentes,
                r.Risco.ControlesAdicionais,
                r.Risco.Status))
            .ToListAsync(ct);

        var ocorrencias = await _db.Acidentes
            .Where(a => a.TrabalhadorId == request.Id
                || _db.AcidentesEnvolvidos.Any(e => e.AcidenteId == a.Id && e.TrabalhadorId == request.Id))
            .OrderByDescending(a => a.Data)
            .Select(a => new OcorrenciaDto(
                a.Id,
                a.Tipo,
                a.Data,
                a.Local,
                a.Descricao,
                a.Gravidade,
                a.HouveAfastamento,
                a.DiasAfastamento,
                a.Status,
                _db.AcidentesEnvolvidos.Any(e => e.AcidenteId == a.Id && e.TrabalhadorId == request.Id && e.Papel == PapelEnvolvido.Testemunha)
                    ? PapelEnvolvido.Testemunha
                    : PapelEnvolvido.Envolvido))
            .ToListAsync(ct);

        var assinaturas = await _db.DocumentoSignatarios
            .Where(s => s.TrabalhadorId == request.Id)
            .OrderByDescending(s => s.AssinadoEm)
            .Select(s => new AssinaturaPerfilDto(
                s.Id,
                s.DocumentoAssinaturaId,
                s.DocumentoAssinatura!.EntidadeTipo,
                s.DocumentoAssinatura.EntidadeId,
                s.MetodoAutenticacao,
                s.AssinadoEm,
                s.IpAddress,
                s.DocumentoAssinatura.PdfConteudo != null,
                s.FotoEvidenciaConteudo != null,
                s.FotoEvidenciaHash,
                s.FotoEvidenciaConteudo,
                s.FotoEvidenciaContentType))
            .ToListAsync(ct);

        return new PerfilCompletoTrabalhadorDto(
            trabalhador.Id,
            trabalhador.Nome,
            trabalhador.Matricula ?? string.Empty,
            podeVerDadoSensivel ? trabalhador.Cpf : MascaraDocumento.Cpf(trabalhador.Cpf),
            podeVerDadoSensivel ? trabalhador.Rg : MascaraDocumento.Rg(trabalhador.Rg),
            trabalhador.ObraId,
            obra?.Nome ?? string.Empty,
            trabalhador.FuncaoId,
            funcaoNome ?? string.Empty,
            trabalhador.Vinculo,
            trabalhador.DataAdmissao,
            trabalhador.TemFoto,
            trabalhador.TemBiometria,
            obra?.LogoConteudo,
            statusAptidao,
            asos,
            episAtivos,
            frequenciaTrocas,
            treinamentos,
            new AssiduidadeDdsDto(totalDdsRealizados, totalDdsParticipados),
            riscos,
            ocorrencias,
            assinaturas,
            trocasDoAno.Count,
            motivosTroca,
            trabalhador.EmpresaId,
            empresaRazaoSocial,
            trabalhador.ContratoId,
            numeroContrato,
            cbo);
    }
}
