using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.GeracaoPgr;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.ExigenciasCliente;

public record PfacsResumoDto(Guid Id, string Numero, int Revisao, string AtividadeNome, string? Area, DateTime DataElaboracao,
    DateTime? DataVencimento, List<string> AtividadesCriticas, int Pendencias);

public record PfacsAnexoDto(Guid Id, TipoAnexoPfacs Tipo, string ArquivoNome);

public record AtividadeCriticaPfacsDto(string Codigo, string Texto, bool Marcada);

public record AnexoExigidoPfacsDto(TipoAnexoPfacs Tipo, string Rotulo, bool Enviado);

public class PfacsDto
{
    public Guid Id { get; set; }
    public Guid ObraId { get; set; }
    public string ObraNome { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public int Revisao { get; set; }
    public Guid? AtividadeId { get; set; }
    public string AtividadeNome { get; set; } = string.Empty;
    public string? Area { get; set; }
    public string? Equipamento { get; set; }
    public bool Rotineira { get; set; }
    public DateTime DataElaboracao { get; set; }
    public DateTime? DataVencimento { get; set; }
    public ConteudoPfacs Conteudo { get; set; } = new();
    public List<PfacsAnexoDto> Anexos { get; set; } = new();
    public List<AtividadeCriticaPfacsDto> Atividades { get; set; } = new();
    public List<AnexoExigidoPfacsDto> AnexosExigidos { get; set; } = new();
    public List<PendenciaPfacs> Pendencias { get; set; } = new();
    // Muda a cada gravação: quem salva por cima de uma versão antiga recebe aviso em vez de apagar o trabalho do outro.
    public string Versao { get; set; } = string.Empty;
}

public interface IPfacsPdfService
{
    byte[] Gerar(PfacsDto pfacs);
}

internal static class PfacsAcesso
{
    public static async Task<Pfacs> CarregarAsync(IAppDbContext db, Guid id, CancellationToken ct)
    {
        var p = await db.Pfacs.Include(x => x.Obra).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException("PFACS não encontrado.");
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, p.ObraId, ct);
        return p;
    }

    public static string Versao(Pfacs p) => (p.UpdatedAtUtc ?? p.CreatedAtUtc).Ticks.ToString();
}

// ---------- Consulta ----------
public record ListarPfacsQuery(Guid ObraId) : IRequest<List<PfacsResumoDto>>;

public class ListarPfacsQueryHandler(IAppDbContext db) : IRequestHandler<ListarPfacsQuery, List<PfacsResumoDto>>
{
    public async Task<List<PfacsResumoDto>> Handle(ListarPfacsQuery r, CancellationToken ct)
    {
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        var lista = await db.Pfacs.AsNoTracking().Where(p => p.ObraId == r.ObraId).OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct);
        var ids = lista.Select(p => p.Id).ToList();
        // Só o tipo: o conteúdo dos arquivos não é lido para montar a lista.
        var anexos = await db.PfacsAnexos.Where(a => ids.Contains(a.PfacsId)).Select(a => new { a.PfacsId, a.Tipo }).ToListAsync(ct);
        return lista.Select(p =>
        {
            var c = RegrasPfacs.Ler(p.ConteudoJson);
            var tipos = anexos.Where(a => a.PfacsId == p.Id).Select(a => a.Tipo).ToList();
            return new PfacsResumoDto(p.Id, p.Numero, p.Revisao, p.AtividadeNome, p.Area, p.DataElaboracao, p.DataVencimento,
                c.AtividadesCriticas, RegrasPfacs.Pendencias(p, c, tipos).Count);
        }).ToList();
    }
}

public record ObterPfacsQuery(Guid Id) : IRequest<PfacsDto>;

public class ObterPfacsQueryHandler(IAppDbContext db) : IRequestHandler<ObterPfacsQuery, PfacsDto>
{
    public async Task<PfacsDto> Handle(ObterPfacsQuery r, CancellationToken ct)
    {
        var p = await PfacsAcesso.CarregarAsync(db, r.Id, ct);
        var c = RegrasPfacs.Ler(p.ConteudoJson);
        var anexos = await db.PfacsAnexos.Where(a => a.PfacsId == p.Id).OrderBy(a => a.Tipo).ThenBy(a => a.CreatedAtUtc)
            .Select(a => new PfacsAnexoDto(a.Id, a.Tipo, a.ArquivoNome)).ToListAsync(ct);
        var tipos = anexos.Select(a => a.Tipo).ToHashSet();
        return new PfacsDto
        {
            Id = p.Id, ObraId = p.ObraId, ObraNome = p.Obra!.Nome, Numero = p.Numero, Revisao = p.Revisao, AtividadeId = p.AtividadeId,
            AtividadeNome = p.AtividadeNome, Area = p.Area, Equipamento = p.Equipamento, Rotineira = p.Rotineira,
            DataElaboracao = p.DataElaboracao, DataVencimento = p.DataVencimento, Conteudo = c, Anexos = anexos,
            Atividades = RegrasPfacs.Atividades.Select(a => new AtividadeCriticaPfacsDto(a.Codigo, a.Texto, c.AtividadesCriticas.Contains(a.Codigo))).ToList(),
            AnexosExigidos = RegrasPfacs.AnexosExigidos(c).Select(t => new AnexoExigidoPfacsDto(t, RegrasPfacs.RotuloAnexo(t), tipos.Contains(t))).ToList(),
            Pendencias = RegrasPfacs.Pendencias(p, c, tipos), Versao = PfacsAcesso.Versao(p),
        };
    }
}

// ---------- Criação (do zero ou copiando um anterior) ----------
public record CriarPfacsCommand(Guid ObraId, Guid? AtividadeId, string? AtividadeNome, Guid? CopiarDeId) : IRequest<Guid>;

public class CriarPfacsCommandValidator : AbstractValidator<CriarPfacsCommand>
{
    public CriarPfacsCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty();
        RuleFor(x => x.AtividadeNome).MaximumLength(300);
        RuleFor(x => x.AtividadeNome).NotEmpty().When(x => x.AtividadeId is null && x.CopiarDeId is null)
            .WithMessage("Escolha a atividade do PGR ou escreva o nome dela.");
    }
}

public class CriarPfacsCommandHandler(IAppDbContext db, IGeradorNumeroDocumentoService numerador) : IRequestHandler<CriarPfacsCommand, Guid>
{
    public async Task<Guid> Handle(CriarPfacsCommand r, CancellationToken ct)
    {
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        var p = new Pfacs { ObraId = r.ObraId, DataElaboracao = FusoBrasilia.Hoje(), ConteudoJson = RegrasPfacs.Gravar(RegrasPfacs.Inicial()) };

        if (r.CopiarDeId is { } origemId)
        {
            var o = await db.Pfacs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == origemId && x.ObraId == r.ObraId, ct)
                ?? throw new KeyNotFoundException("PFACS de origem não encontrado.");
            // A cópia não leva vencimento, anexos nem equipe: valem para o serviço de origem e precisam ser conferidos de novo.
            var c = RegrasPfacs.Ler(o.ConteudoJson);
            c.Executantes.Clear();
            (p.AtividadeId, p.AtividadeNome, p.Area, p.Equipamento, p.Rotineira) = (o.AtividadeId, o.AtividadeNome, o.Area, o.Equipamento, o.Rotineira);
            p.ConteudoJson = RegrasPfacs.Gravar(c);
        }
        if (r.AtividadeId is { } atividadeId)
        {
            p.AtividadeNome = await db.Atividades.Where(a => a.Id == atividadeId && a.ObraId == r.ObraId).Select(a => a.Nome).FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException("Atividade não encontrada nesta obra.");
            p.AtividadeId = atividadeId;
        }
        else if (ExigenciasClienteAcesso.Texto(r.AtividadeNome) is { } nome)
        {
            p.AtividadeNome = nome;
            p.AtividadeId = null;
        }
        if (p.AtividadeNome.Length > 300) p.AtividadeNome = p.AtividadeNome[..300];

        p.Numero = await numerador.GerarAsync("PFACS", ct);
        db.Pfacs.Add(p);
        await db.SaveChangesAsync(ct);
        return p.Id;
    }
}

// ---------- Edição ----------
public record SalvarPfacsCommand(Guid Id, string AtividadeNome, string? Area, string? Equipamento, bool Rotineira, int Revisao,
    DateTime DataElaboracao, DateTime? DataVencimento, ConteudoPfacs Conteudo, string Versao) : IRequest;

public class SalvarPfacsCommandValidator : AbstractValidator<SalvarPfacsCommand>
{
    private const int TamanhoMaximo = 300_000;

    public SalvarPfacsCommandValidator()
    {
        RuleFor(x => x.AtividadeNome).NotEmpty().WithMessage("Informe a atividade.").MaximumLength(300);
        RuleFor(x => x.Area).MaximumLength(200);
        RuleFor(x => x.Equipamento).MaximumLength(200);
        RuleFor(x => x.Revisao).InclusiveBetween(0, 999).WithMessage("A revisão vai de 0 a 999.");
        RuleFor(x => x.DataElaboracao).NotEmpty().WithMessage("Informe a data de elaboração.");
        RuleFor(x => x.DataVencimento).Must((x, v) => v is null || v.Value.Date >= x.DataElaboracao.Date).WithMessage("O vencimento não pode ser anterior à elaboração.");
        RuleFor(x => x.Conteudo).NotNull();
        RuleFor(x => x.Conteudo.AtividadesCriticas).Must(l => l.All(c => RegrasPfacs.Atividades.Any(a => a.Codigo == c)))
            .When(x => x.Conteudo?.AtividadesCriticas is not null).WithMessage("Atividade crítica desconhecida.");
        RuleFor(x => x.Conteudo).Must(c => RegrasPfacs.Gravar(c).Length <= TamanhoMaximo).When(x => x.Conteudo is not null)
            .WithMessage("O texto do PFACS ficou grande demais. Coloque o detalhamento extra em um anexo.");
    }
}

public class SalvarPfacsCommandHandler(IAppDbContext db) : IRequestHandler<SalvarPfacsCommand>
{
    public async Task Handle(SalvarPfacsCommand r, CancellationToken ct)
    {
        var p = await PfacsAcesso.CarregarAsync(db, r.Id, ct);
        if (PfacsAcesso.Versao(p) != r.Versao)
            throw new InvalidOperationException("Outra pessoa salvou este PFACS enquanto você editava. Recarregue a tela para não apagar a alteração dela.");

        var ids = r.Conteudo.Executantes.Where(e => e.TrabalhadorId is not null).Select(e => e.TrabalhadorId!.Value).Distinct().ToList();
        if (ids.Count > 0 && await db.Trabalhadores.CountAsync(t => ids.Contains(t.Id) && t.ObraId == p.ObraId, ct) != ids.Count)
            throw new InvalidOperationException("Há executante que não pertence a esta obra. Confira a equipe.");

        p.AtividadeNome = r.AtividadeNome.Trim();
        p.Area = ExigenciasClienteAcesso.Texto(r.Area);
        p.Equipamento = ExigenciasClienteAcesso.Texto(r.Equipamento);
        p.Rotineira = r.Rotineira;
        p.Revisao = r.Revisao;
        p.DataElaboracao = r.DataElaboracao.Date;
        p.DataVencimento = r.DataVencimento?.Date;
        p.ConteudoJson = RegrasPfacs.Gravar(r.Conteudo);
        await db.SaveChangesAsync(ct);
    }
}

public record ExcluirPfacsCommand(Guid Id) : IRequest;

public class ExcluirPfacsCommandHandler(IAppDbContext db) : IRequestHandler<ExcluirPfacsCommand>
{
    public async Task Handle(ExcluirPfacsCommand r, CancellationToken ct)
    {
        (await PfacsAcesso.CarregarAsync(db, r.Id, ct)).Ativo = false;
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Anexos ----------
public record AnexarPfacsCommand(Guid PfacsId, TipoAnexoPfacs Tipo, ArquivoExigencia? Arquivo) : IRequest<Guid>;

public class AnexarPfacsCommandValidator : AbstractValidator<AnexarPfacsCommand>
{
    public AnexarPfacsCommandValidator()
    {
        RuleFor(x => x.Tipo).IsInEnum();
        RuleFor(x => x.Arquivo).NotNull().WithMessage("Escolha o arquivo.")
            .Must(ExigenciasClienteAcesso.ArquivoValido).WithMessage(ExigenciasClienteAcesso.MensagemArquivo);
    }
}

public class AnexarPfacsCommandHandler(IAppDbContext db) : IRequestHandler<AnexarPfacsCommand, Guid>
{
    public async Task<Guid> Handle(AnexarPfacsCommand r, CancellationToken ct)
    {
        await PfacsAcesso.CarregarAsync(db, r.PfacsId, ct);
        var a = new PfacsAnexo
        {
            PfacsId = r.PfacsId, Tipo = r.Tipo, ArquivoNome = Path.GetFileName(r.Arquivo!.Nome),
            ArquivoContentType = r.Arquivo.ContentType, ArquivoConteudo = r.Arquivo.Conteudo,
        };
        db.PfacsAnexos.Add(a);
        await db.SaveChangesAsync(ct);
        return a.Id;
    }
}

public record RemoverAnexoPfacsCommand(Guid PfacsId, Guid AnexoId) : IRequest;

public class RemoverAnexoPfacsCommandHandler(IAppDbContext db) : IRequestHandler<RemoverAnexoPfacsCommand>
{
    public async Task Handle(RemoverAnexoPfacsCommand r, CancellationToken ct)
    {
        await PfacsAcesso.CarregarAsync(db, r.PfacsId, ct);
        var a = await db.PfacsAnexos.FirstOrDefaultAsync(x => x.Id == r.AnexoId && x.PfacsId == r.PfacsId, ct)
            ?? throw new KeyNotFoundException("Anexo não encontrado.");
        a.Ativo = false;
        await db.SaveChangesAsync(ct);
    }
}

public record BaixarAnexoPfacsQuery(Guid PfacsId, Guid AnexoId) : IRequest<ArquivoExigencia>;

public class BaixarAnexoPfacsQueryHandler(IAppDbContext db) : IRequestHandler<BaixarAnexoPfacsQuery, ArquivoExigencia>
{
    public async Task<ArquivoExigencia> Handle(BaixarAnexoPfacsQuery r, CancellationToken ct) =>
        await db.PfacsAnexos.Where(a => a.Id == r.AnexoId && a.PfacsId == r.PfacsId)
            .Select(a => new ArquivoExigencia(a.ArquivoNome, a.ArquivoContentType, a.ArquivoConteudo)).FirstOrDefaultAsync(ct)
        ?? throw new KeyNotFoundException("Anexo não encontrado.");
}

public record ExportarPfacsPdfQuery(Guid Id) : IRequest<ArquivoExigencia>;

public class ExportarPfacsPdfQueryHandler(IMediator mediator, IPfacsPdfService pdf) : IRequestHandler<ExportarPfacsPdfQuery, ArquivoExigencia>
{
    public async Task<ArquivoExigencia> Handle(ExportarPfacsPdfQuery r, CancellationToken ct)
    {
        var p = await mediator.Send(new ObterPfacsQuery(r.Id), ct);
        return new($"{p.Numero}-rev{p.Revisao:00}.pdf", "application/pdf", pdf.Gerar(p));
    }
}

// ---------- Dados que o sistema já tem ----------
public class SugestaoPfacsDto
{
    // Só os campos que o sistema conhece vêm preenchidos; a tela usa para completar o que está vazio.
    public ConteudoPfacs Conteudo { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
}

public record SugerirPfacsQuery(Guid Id, List<Guid> TrabalhadorIds, List<string> AtividadesCriticas) : IRequest<SugestaoPfacsDto>;

public class SugerirPfacsQueryHandler(IAppDbContext db) : IRequestHandler<SugerirPfacsQuery, SugestaoPfacsDto>
{
    private static readonly string[] Eletricas = ["elétric", "eletric", "furadeira", "serra circular", "serra mármore", "lixadeira", "esmerilhadeira", "vibrador", "betoneira", "martelete", "parafusadeira", "policorte", "máquina de solda"];
    private static readonly string[] Especiais = ["caminhão", "guindaste", "guindauto", "munck", "escavadeira", "plataforma", "compressor", "gerador", "rolo compact", "carregadeira", "motoniveladora", "empilhadeira", "bomba de concreto", "talha", "tirfor", "cesto"];

    public async Task<SugestaoPfacsDto> Handle(SugerirPfacsQuery r, CancellationToken ct)
    {
        var p = await PfacsAcesso.CarregarAsync(db, r.Id, ct);
        var s = new SugestaoPfacsDto();
        var c = s.Conteudo;
        if (r.AtividadesCriticas.Count == 0) s.Avisos.Add("Marque as atividades críticas para trazer as normas e os procedimentos.");
        else c.Normas = string.Join('\n', RegrasPfacs.NormasSugeridas(r.AtividadesCriticas));

        await DaEquipeAsync(p, r.TrabalhadorIds, s, ct);
        await DaAtividadeAsync(p, s, ct);

        var contratos = await db.Contratos.AsNoTracking().Include(x => x.Empresa)
            .Where(x => x.ObraId == p.ObraId && x.DataEncerramento == null).ToListAsync(ct);
        foreach (var e in contratos.Select(x => x.Empresa).Where(e => e is not null).DistinctBy(e => e!.Id))
        {
            c.Terceiros.Add(new() { Nome = e!.RazaoSocial, Especialidade = e.TipoServicoPrestado ?? "" });
            if (e.Bloqueada) s.Avisos.Add($"{e.RazaoSocial} está bloqueada em Terceirizado. Resolva antes de usar nesta atividade.");
        }
        if (c.Terceiros.Count > 0) s.Avisos.Add("Terceiros: deixe só as empresas desta atividade e informe a comprovação da especialidade.");

        await DaEmergenciaAsync(p, s, ct);
        return s;
    }

    private async Task DaEquipeAsync(Pfacs p, List<Guid> ids, SugestaoPfacsDto s, CancellationToken ct)
    {
        if (ids.Count == 0) { s.Avisos.Add("Escolha a equipe para trazer funções, quantidades e EPIs."); return; }
        var equipe = await db.Trabalhadores.AsNoTracking().Where(t => ids.Contains(t.Id) && t.ObraId == p.ObraId)
            .Select(t => new { t.Nome, t.FuncaoId, t.EquipeId, Funcao = t.Funcao!.Nome, Empresa = t.Empresa != null ? t.Empresa.RazaoSocial : null, t.Turno })
            .ToListAsync(ct);
        string Empresa(string? e) => e ?? s.Conteudo.EmpresaContratada;

        s.Conteudo.RecursosHumanos = equipe.GroupBy(t => (t.Funcao, Empresa: Empresa(t.Empresa), Turno: t.Turno ?? ""))
            .OrderBy(g => g.Key.Funcao).ThenBy(g => g.Key.Turno)
            .Select(g => new RecursoHumanoPfacs { Cargo = g.Key.Funcao, Quantidade = g.Count(), Empresa = g.Key.Empresa, Horario = g.Key.Turno }).ToList();

        var equipeIds = equipe.Where(t => t.EquipeId != null).Select(t => t.EquipeId!.Value).Distinct().ToList();
        s.Conteudo.Responsaveis = (await db.Equipes.AsNoTracking().Where(e => equipeIds.Contains(e.Id) && e.Encarregado != null)
                .Select(e => new { e.Encarregado!.Id, e.Encarregado.Nome, Funcao = e.Encarregado.Funcao!.Nome, Empresa = e.Encarregado.Empresa != null ? e.Encarregado.Empresa.RazaoSocial : null, e.Encarregado.Turno })
                .ToListAsync(ct)).DistinctBy(e => e.Id)
            .Select(e => new ResponsavelPfacs { Nome = e.Nome, Cargo = e.Funcao, Empresa = Empresa(e.Empresa), Turno = e.Turno ?? "" }).ToList();

        // Matriz da obra; sem matriz própria, vale a geral (mesma regra da entrega de EPI).
        var funcoes = equipe.Select(t => t.FuncaoId).Distinct().ToList();
        var daObra = await db.MatrizEpiFuncoes.AnyAsync(m => m.ObraId == p.ObraId, ct);
        var epis = await db.MatrizEpiFuncoes.AsNoTracking()
            .Where(m => funcoes.Contains(m.FuncaoId) && (daObra ? m.ObraId == p.ObraId : m.ObraId == null))
            .Select(m => m.CatalogoEpi!.Nome).Distinct().ToListAsync(ct);
        s.Conteudo.Epis = string.Join('\n', epis.Order());
        if (epis.Count == 0) s.Avisos.Add("As funções da equipe não têm EPI na matriz. Preencha os EPIs à mão.");
    }

    private async Task DaAtividadeAsync(Pfacs p, SugestaoPfacsDto s, CancellationToken ct)
    {
        var c = s.Conteudo;
        var a = p.AtividadeId is null ? null : await db.Atividades.AsNoTracking().FirstOrDefaultAsync(x => x.Id == p.AtividadeId, ct);
        if (a is null) { s.Avisos.Add("A atividade não está ligada ao PGR. Preencha escopo, etapas e riscos à mão."); return; }

        c.Escopo = a.Descricao ?? a.Nome;
        foreach (var f in (a.Ferramentas ?? "").Split(['\n', ';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            bool Tem(string[] termos) => termos.Any(t => f.Contains(t, StringComparison.OrdinalIgnoreCase));
            if (Tem(Especiais)) c.EquipamentosEspeciais += f + "\n";
            else if (Tem(Eletricas)) c.FerramentasEletricas += f + "\n";
            else c.FerramentasManuais += f + "\n";
        }
        c.EquipamentosEspeciais = c.EquipamentosEspeciais.Trim();
        c.FerramentasEletricas = c.FerramentasEletricas.Trim();
        c.FerramentasManuais = c.FerramentasManuais.Trim();
        c.Epcs = string.Join('\n', await db.AtividadeEpcs.AsNoTracking().Where(e => e.AtividadeId == a.Id).Select(e => e.CatalogoEpc!.Nome).Distinct().OrderBy(n => n).ToListAsync(ct));

        // A APR aprovada já traz a sequência do serviço; sem ela, os riscos do PGR entram em uma etapa só, para dividir.
        var apr = await db.Aprs.AsNoTracking().Include(x => x.Etapas).ThenInclude(e => e.Riscos)
            .Where(x => x.AtividadeId == a.Id && x.Status == StatusApr.Aprovada).OrderByDescending(x => x.Data).FirstOrDefaultAsync(ct);
        if (apr is not null)
        {
            c.Etapas = apr.Etapas.Where(e => e.Ativo).OrderBy(e => e.Ordem).Select(e => new EtapaPfacs
            {
                Titulo = e.Descricao,
                Riscos = e.Riscos.Where(x => x.Ativo).Select(x => new RiscoPfacs { Perigo = x.PerigoEventoPerigoso, Medidas = x.MedidasPrevencao ?? "" }).ToList(),
            }).ToList();
            s.Avisos.Add($"Etapas trazidas da {apr.NumeroApr ?? "APR"}. Descreva o passo a passo de cada uma.");
            return;
        }

        var riscos = await db.Riscos.AsNoTracking().Include(x => x.Perigo).Include(x => x.Medidas).Where(x => x.AtividadeId == a.Id)
            .OrderByDescending(x => x.NivelRisco).ToListAsync(ct);
        if (riscos.Count == 0) { s.Avisos.Add("Esta atividade ainda não tem riscos no PGR. Preencha as etapas à mão."); return; }
        c.Etapas.Add(new()
        {
            Titulo = a.Nome,
            Passos = a.CondicoesExecucao ?? "",
            Riscos = riscos.Select(x =>
            {
                // Medida sugerida e ainda não validada no PGR não entra.
                var medidas = x.Medidas.Where(m => m.Ativo && m.Status == StatusMedidaPrevencao.Validada).OrderBy(m => m.Fase).ThenBy(m => m.Ordem).Select(m => m.Texto).ToList();
                if (medidas.Count == 0) medidas = new[] { x.ControlesExistentes, x.ControlesAdicionais }.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!.Trim()).ToList();
                return new RiscoPfacs { Perigo = x.Perigo?.Nome ?? "", Medidas = string.Join('\n', medidas) };
            }).ToList(),
        });
        s.Avisos.Add("Os riscos do PGR vieram em uma etapa só. Divida na ordem real do serviço.");
    }

    private async Task DaEmergenciaAsync(Pfacs p, SugestaoPfacsDto s, CancellationToken ct)
    {
        var json = await db.GeracoesPgrEap.AsNoTracking().Where(g => g.ObraId == p.ObraId && g.Status == StatusGeracaoPgrEap.Aprovado)
            .OrderByDescending(g => g.AprovadoEmUtc).Select(g => g.EstruturaJson).FirstOrDefaultAsync(ct);
        if (json is null) { s.Avisos.Add("O PGR da obra ainda não foi aprovado no sistema. Preencha hospital, contatos e resgate à mão."); return; }
        var d = SerializacaoGeracao.Ler(json).Complementares;
        var linhas = d.ContatosEmergencia.Where(x => !string.IsNullOrWhiteSpace(x.Telefone) || !string.IsNullOrWhiteSpace(x.Endereco))
            .Select(x => string.Join(" – ", new[] { x.Local, x.Endereco, x.Telefone, x.TempoMinutos is { } m ? $"cerca de {m} min da obra" : null }.Where(t => !string.IsNullOrWhiteSpace(t))));
        s.Conteudo.PlanoEmergencia = string.Join('\n', linhas);
        if (s.Conteudo.PlanoEmergencia.Length > 0) s.Avisos.Add("Emergência: vieram os contatos do PGR. Descreva o resgate específico desta atividade.");
    }
}
