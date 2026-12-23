using AAHBRANT.SST.Application.Acidentes.Commands;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.ExigenciasCliente;

public record ArquivoExigencia(string Nome, string ContentType, byte[] Conteudo);

public static class ExigenciasClienteAcesso
{
    // A consulta passa pelo filtro de escopo: obra de outro usuário aparece como inexistente.
    public static async Task<Obra> ObraAtivaAsync(IAppDbContext db, Guid obraId, CancellationToken ct)
    {
        var obra = await db.Obras.FirstOrDefaultAsync(o => o.Id == obraId, ct) ?? throw new KeyNotFoundException("Obra não encontrada.");
        if (obra.ExigenciasInterCementDesde is null)
            throw new InvalidOperationException("Esta obra não segue as exigências da InterCement. Ligue a opção no cadastro da obra.");
        return obra;
    }

    public static string? Texto(string? t) => string.IsNullOrWhiteSpace(t) ? null : t.Trim();

    public static bool ArquivoValido(ArquivoExigencia? a) => a is null ||
        (a.Conteudo.Length > 0 && a.Conteudo.LongLength <= DocumentosOcorrencia.TamanhoMaximo && a.Nome.Length <= 255
         && DocumentosOcorrencia.TiposPermitidos.Contains(a.ContentType) && ValidadorAssinaturaArquivo.AssinaturaConfere(a.Conteudo, a.ContentType));

    public const string MensagemArquivo = "Envie PDF, imagem (JPG/PNG), Word (.docx) ou Excel (.xlsx) de até 20 MB.";
}

// ---------- Liga/desliga por obra ----------
public record DefinirExigenciasInterCementCommand(Guid ObraId, bool Ativa, DateTime? Desde) : IRequest;

public class DefinirExigenciasInterCementCommandHandler(IAppDbContext db) : IRequestHandler<DefinirExigenciasInterCementCommand>
{
    public async Task Handle(DefinirExigenciasInterCementCommand r, CancellationToken ct)
    {
        var obra = await db.Obras.FirstOrDefaultAsync(o => o.Id == r.ObraId, ct) ?? throw new KeyNotFoundException("Obra não encontrada.");
        // Desligar não apaga nada: os registros voltam a aparecer se a opção for religada.
        obra.ExigenciasInterCementDesde = r.Ativa ? (r.Desde ?? obra.ExigenciasInterCementDesde ?? FusoBrasilia.Hoje()).Date : null;
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Documentos com validade ----------
public class DocumentoExigenciaDto
{
    public Guid Id { get; set; }
    public TipoDocumentoExigencia Tipo { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? Numero { get; set; }
    public string? ResponsavelTecnico { get; set; }
    public DateTime? DataEmissao { get; set; }
    public DateTime? DataValidade { get; set; }
    public SituacaoBancoDoc Situacao { get; set; }
    public DateTime? DataEnvio { get; set; }
    public string? MotivoReprovacao { get; set; }
    public string? Observacoes { get; set; }
    public string? ArquivoNome { get; set; }
}

public record ListarDocumentosExigenciaQuery(Guid ObraId) : IRequest<List<DocumentoExigenciaDto>>;

public class ListarDocumentosExigenciaQueryHandler(IAppDbContext db) : IRequestHandler<ListarDocumentosExigenciaQuery, List<DocumentoExigenciaDto>>
{
    public async Task<List<DocumentoExigenciaDto>> Handle(ListarDocumentosExigenciaQuery r, CancellationToken ct)
    {
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        return await db.DocumentosExigenciaCliente.AsNoTracking().Where(d => d.ObraId == r.ObraId)
            .OrderBy(d => d.Tipo).ThenBy(d => d.Titulo)
            .Select(d => new DocumentoExigenciaDto
            {
                Id = d.Id, Tipo = d.Tipo, Titulo = d.Titulo, Numero = d.Numero, ResponsavelTecnico = d.ResponsavelTecnico,
                DataEmissao = d.DataEmissao, DataValidade = d.DataValidade, Situacao = d.Situacao, DataEnvio = d.DataEnvio,
                MotivoReprovacao = d.MotivoReprovacao, Observacoes = d.Observacoes, ArquivoNome = d.ArquivoNome,
            }).ToListAsync(ct);
    }
}

// Id nulo = novo. Sem arquivo na edição = mantém o anexo atual.
public record SalvarDocumentoExigenciaCommand(Guid? Id, Guid ObraId, TipoDocumentoExigencia Tipo, string Titulo, string? Numero,
    string? ResponsavelTecnico, DateTime? DataEmissao, DateTime? DataValidade, SituacaoBancoDoc Situacao, DateTime? DataEnvio,
    string? MotivoReprovacao, string? Observacoes, ArquivoExigencia? Arquivo) : IRequest<Guid>;

public class SalvarDocumentoExigenciaCommandValidator : AbstractValidator<SalvarDocumentoExigenciaCommand>
{
    public SalvarDocumentoExigenciaCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty();
        RuleFor(x => x.Tipo).IsInEnum().WithMessage("Escolha o tipo do documento.");
        RuleFor(x => x.Situacao).IsInEnum();
        RuleFor(x => x.Titulo).NotEmpty().WithMessage("Informe o título.").MaximumLength(200);
        RuleFor(x => x.Numero).MaximumLength(60);
        RuleFor(x => x.ResponsavelTecnico).MaximumLength(200);
        RuleFor(x => x.Observacoes).MaximumLength(1000);
        RuleFor(x => x.DataValidade).GreaterThanOrEqualTo(x => x.DataEmissao)
            .When(x => x.DataEmissao.HasValue && x.DataValidade.HasValue).WithMessage("A validade não pode ser anterior à emissão.");
        // ART: número, responsável e vigência são o que o manual manda conferir (item 4).
        RuleFor(x => x.Numero).NotEmpty().When(x => x.Tipo == TipoDocumentoExigencia.Art).WithMessage("Informe o número da ART.");
        RuleFor(x => x.ResponsavelTecnico).NotEmpty().When(x => x.Tipo == TipoDocumentoExigencia.Art).WithMessage("Informe o responsável técnico da ART.");
        SituacaoBancoDocRegras.Aplicar(this, x => x.Situacao, x => x.DataEnvio, x => x.MotivoReprovacao);
        RuleFor(x => x.Arquivo).Must(ExigenciasClienteAcesso.ArquivoValido).WithMessage(ExigenciasClienteAcesso.MensagemArquivo);
    }
}

public static class SituacaoBancoDocRegras
{
    public static void Aplicar<T>(AbstractValidator<T> v, System.Linq.Expressions.Expression<Func<T, SituacaoBancoDoc>> situacao,
        System.Linq.Expressions.Expression<Func<T, DateTime?>> envio, System.Linq.Expressions.Expression<Func<T, string?>> motivo)
    {
        var s = situacao.Compile();
        v.RuleFor(envio).NotNull().When(x => s(x) != SituacaoBancoDoc.NaoEnviado).WithMessage("Informe a data do envio ao BancoDoc.");
        v.RuleFor(envio).Must(d => d is null || d.Value.Date <= FusoBrasilia.Hoje()).WithMessage("A data do envio não pode ser futura.");
        v.RuleFor(motivo).NotEmpty().When(x => s(x) == SituacaoBancoDoc.Reprovado).WithMessage("Informe o motivo da reprovação.");
        v.RuleFor(motivo).MaximumLength(500);
    }
}

public class SalvarDocumentoExigenciaCommandHandler(IAppDbContext db) : IRequestHandler<SalvarDocumentoExigenciaCommand, Guid>
{
    public async Task<Guid> Handle(SalvarDocumentoExigenciaCommand r, CancellationToken ct)
    {
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        DocumentoExigenciaCliente d;
        if (r.Id is { } id)
            d = await db.DocumentosExigenciaCliente.FirstOrDefaultAsync(x => x.Id == id && x.ObraId == r.ObraId, ct)
                ?? throw new KeyNotFoundException("Documento não encontrado.");
        else
            db.DocumentosExigenciaCliente.Add(d = new DocumentoExigenciaCliente { ObraId = r.ObraId });

        d.Tipo = r.Tipo;
        d.Titulo = r.Titulo.Trim();
        d.Numero = ExigenciasClienteAcesso.Texto(r.Numero);
        d.ResponsavelTecnico = ExigenciasClienteAcesso.Texto(r.ResponsavelTecnico);
        d.DataEmissao = r.DataEmissao?.Date;
        d.DataValidade = r.DataValidade?.Date;
        d.Situacao = r.Situacao;
        d.DataEnvio = r.Situacao == SituacaoBancoDoc.NaoEnviado ? null : r.DataEnvio?.Date;
        d.MotivoReprovacao = r.Situacao == SituacaoBancoDoc.Reprovado ? ExigenciasClienteAcesso.Texto(r.MotivoReprovacao) : null;
        d.Observacoes = ExigenciasClienteAcesso.Texto(r.Observacoes);
        if (r.Arquivo is { } a) { d.ArquivoNome = Path.GetFileName(a.Nome); d.ArquivoContentType = a.ContentType; d.ArquivoConteudo = a.Conteudo; }
        await db.SaveChangesAsync(ct);
        return d.Id;
    }
}

public record ExcluirDocumentoExigenciaCommand(Guid Id) : IRequest;

public class ExcluirDocumentoExigenciaCommandHandler(IAppDbContext db) : IRequestHandler<ExcluirDocumentoExigenciaCommand>
{
    public async Task Handle(ExcluirDocumentoExigenciaCommand r, CancellationToken ct)
    {
        var d = await db.DocumentosExigenciaCliente.FirstOrDefaultAsync(x => x.Id == r.Id, ct) ?? throw new KeyNotFoundException("Documento não encontrado.");
        d.Ativo = false;
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Envio mensal ao BancoDoc ----------
public record ListarCompetenciasExigenciaQuery(Guid ObraId) : IRequest<List<CompetenciaExigenciaDto>>;

public class ListarCompetenciasExigenciaQueryHandler(IAppDbContext db) : IRequestHandler<ListarCompetenciasExigenciaQuery, List<CompetenciaExigenciaDto>>
{
    public async Task<List<CompetenciaExigenciaDto>> Handle(ListarCompetenciasExigenciaQuery r, CancellationToken ct)
    {
        var obra = await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        var gravadas = await db.CompetenciasExigenciaCliente.AsNoTracking().Where(c => c.ObraId == r.ObraId).ToListAsync(ct);
        var lista = CompetenciasExigencia.Montar(obra.ExigenciasInterCementDesde!.Value, obra.DataTerminoReal, FusoBrasilia.Hoje(), gravadas);
        lista.Reverse(); // mais recente primeiro
        return lista;
    }
}

public record AtualizarCompetenciaExigenciaCommand(Guid ObraId, int Ano, int Mes, SituacaoBancoDoc Situacao, DateTime? DataEnvio,
    string? MotivoReprovacao, string? Observacoes) : IRequest;

public class AtualizarCompetenciaExigenciaCommandValidator : AbstractValidator<AtualizarCompetenciaExigenciaCommand>
{
    public AtualizarCompetenciaExigenciaCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty();
        RuleFor(x => x.Mes).InclusiveBetween(1, 12);
        RuleFor(x => x.Ano).InclusiveBetween(2020, 2100);
        RuleFor(x => x.Situacao).IsInEnum();
        RuleFor(x => x.Observacoes).MaximumLength(1000);
        SituacaoBancoDocRegras.Aplicar(this, x => x.Situacao, x => x.DataEnvio, x => x.MotivoReprovacao);
    }
}

public class AtualizarCompetenciaExigenciaCommandHandler(IAppDbContext db) : IRequestHandler<AtualizarCompetenciaExigenciaCommand>
{
    public async Task Handle(AtualizarCompetenciaExigenciaCommand r, CancellationToken ct)
    {
        var obra = await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        if (CompetenciasExigencia.Montar(obra.ExigenciasInterCementDesde!.Value, obra.DataTerminoReal, FusoBrasilia.Hoje(), [])
            .All(m => m.Ano != r.Ano || m.Mes != r.Mes))
            throw new InvalidOperationException("Este mês não faz parte do envio desta obra.");
        var c = await db.CompetenciasExigenciaCliente.FirstOrDefaultAsync(x => x.ObraId == r.ObraId && x.Ano == r.Ano && x.Mes == r.Mes, ct);
        if (c is null) db.CompetenciasExigenciaCliente.Add(c = new CompetenciaExigenciaCliente { ObraId = r.ObraId, Ano = r.Ano, Mes = r.Mes });
        c.Situacao = r.Situacao;
        c.DataEnvio = r.Situacao == SituacaoBancoDoc.NaoEnviado ? null : r.DataEnvio?.Date;
        c.MotivoReprovacao = r.Situacao == SituacaoBancoDoc.Reprovado ? ExigenciasClienteAcesso.Texto(r.MotivoReprovacao) : null;
        c.Observacoes = ExigenciasClienteAcesso.Texto(r.Observacoes);
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Desvios ----------
public class DesvioExigenciaDto
{
    public Guid Id { get; set; }
    public OrigemDesvioCliente Origem { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string? Infracao { get; set; }
    public NivelDesvioCliente Nivel { get; set; }
    public DateTime DataConstatacao { get; set; }
    public string? Local { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string? MedidaImediata { get; set; }
    public DateTime? DataNotificacao { get; set; }
    public DateTime? PrazoDefesa { get; set; }
    public DateTime? DataDefesa { get; set; }
    public string? Defesa { get; set; }
    public ResultadoDesvioCliente Resultado { get; set; }
    public DateTime? DataComunicacao { get; set; }
    public string? ComunicadoA { get; set; }
    public string? EvidenciaNome { get; set; }
    public int Reincidencia { get; set; }
    public int SalariosMinimos { get; set; }
    public string? Consequencia { get; set; }
    public bool RiscoBloqueioCadastral { get; set; }
    public bool Isento { get; set; }
    public List<string> PendenciasIsencao { get; set; } = new();
}

public record ListarInfracoesClienteQuery : IRequest<IReadOnlyList<InfracaoCliente>>;

public class ListarInfracoesClienteQueryHandler : IRequestHandler<ListarInfracoesClienteQuery, IReadOnlyList<InfracaoCliente>>
{
    public Task<IReadOnlyList<InfracaoCliente>> Handle(ListarInfracoesClienteQuery r, CancellationToken ct) => Task.FromResult(CatalogoInfracoesCliente.Itens);
}

public record ListarDesviosExigenciaQuery(Guid ObraId) : IRequest<List<DesvioExigenciaDto>>;

public class ListarDesviosExigenciaQueryHandler(IAppDbContext db) : IRequestHandler<ListarDesviosExigenciaQuery, List<DesvioExigenciaDto>>
{
    public async Task<List<DesvioExigenciaDto>> Handle(ListarDesviosExigenciaQuery r, CancellationToken ct)
    {
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        var lista = await db.DesviosExigenciaCliente.AsNoTracking().Where(d => d.ObraId == r.ObraId)
            .Select(d => new DesvioExigenciaDto
            {
                Id = d.Id, Origem = d.Origem, Codigo = d.Codigo, Nivel = d.Nivel, DataConstatacao = d.DataConstatacao, Local = d.Local,
                Descricao = d.Descricao, MedidaImediata = d.MedidaImediata, DataNotificacao = d.DataNotificacao, DataDefesa = d.DataDefesa,
                Defesa = d.Defesa, Resultado = d.Resultado, DataComunicacao = d.DataComunicacao, ComunicadoA = d.ComunicadoA, EvidenciaNome = d.EvidenciaNome,
            }).ToListAsync(ct);

        var reincidencias = RegrasDesvioCliente.Reincidencias(lista.Select(d => (d.Id, d.Codigo, d.DataConstatacao,
            d.Origem == OrigemDesvioCliente.Notificacao && d.Resultado != ResultadoDesvioCliente.PenalidadeCancelada)));
        var bloqueios = RegrasDesvioCliente.ComBloqueioCadastral(lista.Select(d => (d.Id, d.Codigo, d.Nivel, d.DataConstatacao,
            d.Origem == OrigemDesvioCliente.Notificacao && d.Resultado != ResultadoDesvioCliente.PenalidadeCancelada)));
        foreach (var d in lista)
        {
            d.RiscoBloqueioCadastral = bloqueios.Contains(d.Id);
            d.Infracao = CatalogoInfracoesCliente.Obter(d.Codigo)?.Descricao;
            if (d.Origem == OrigemDesvioCliente.Autodeclaracao)
            {
                d.PendenciasIsencao = RegrasDesvioCliente.PendenciasIsencao(d.Codigo, d.MedidaImediata, d.DataComunicacao, d.EvidenciaNome is not null);
                d.Isento = d.PendenciasIsencao.Count == 0;
                continue;
            }
            d.PrazoDefesa = d.DataNotificacao is { } n ? RegrasDesvioCliente.PrazoDefesa(n) : null;
            if (d.Resultado == ResultadoDesvioCliente.PenalidadeCancelada) continue;
            d.Reincidencia = reincidencias[d.Id];
            d.SalariosMinimos = RegrasDesvioCliente.SalariosMinimos(d.Nivel, d.Reincidencia);
            d.Consequencia = RegrasDesvioCliente.Consequencia(d.Nivel, d.Reincidencia);
        }
        return lista.OrderByDescending(d => d.DataConstatacao).ToList();
    }
}

public record SalvarDesvioExigenciaCommand(Guid? Id, Guid ObraId, OrigemDesvioCliente Origem, string Codigo, NivelDesvioCliente? NivelComite,
    DateTime DataConstatacao, string? Local, string Descricao, string? MedidaImediata, DateTime? DataNotificacao, DateTime? DataDefesa,
    string? Defesa, ResultadoDesvioCliente Resultado, DateTime? DataComunicacao, string? ComunicadoA, ArquivoExigencia? Evidencia) : IRequest<Guid>;

public class SalvarDesvioExigenciaCommandValidator : AbstractValidator<SalvarDesvioExigenciaCommand>
{
    public SalvarDesvioExigenciaCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty();
        RuleFor(x => x.Origem).IsInEnum();
        RuleFor(x => x.Resultado).IsInEnum();
        RuleFor(x => x.Codigo).Must(c => CatalogoInfracoesCliente.Obter(c) is not null).WithMessage("Escolha o código da infração.");
        RuleFor(x => x.NivelComite).NotNull().IsInEnum().When(x => x.Codigo == "NT-01").WithMessage("Informe o nível definido pelo Comitê.");
        RuleFor(x => x.DataConstatacao).NotEmpty().Must(d => d.Date <= FusoBrasilia.Hoje()).WithMessage("A data da constatação não pode ser futura.");
        RuleFor(x => x.Descricao).NotEmpty().WithMessage("Descreva o desvio.").MaximumLength(2000);
        RuleFor(x => x.Local).MaximumLength(200);
        RuleFor(x => x.MedidaImediata).MaximumLength(1000);
        RuleFor(x => x.Defesa).MaximumLength(4000);
        RuleFor(x => x.ComunicadoA).MaximumLength(200);
        RuleFor(x => x.DataNotificacao).NotNull().When(x => x.Origem == OrigemDesvioCliente.Notificacao).WithMessage("Informe a data em que a notificação chegou.");
        RuleFor(x => x.DataNotificacao).Must((x, d) => d is null || (d.Value.Date >= x.DataConstatacao.Date && d.Value.Date <= FusoBrasilia.Hoje()))
            .WithMessage("A data da notificação deve ficar entre a constatação e hoje.");
        RuleFor(x => x.DataDefesa).Must((x, d) => d is null || (x.DataNotificacao is { } n && d.Value.Date >= n.Date && d.Value.Date <= FusoBrasilia.Hoje()))
            .WithMessage("A data da defesa deve ficar entre a notificação e hoje.");
        RuleFor(x => x.DataComunicacao).Must((x, d) => d is null || (d.Value.Date >= x.DataConstatacao.Date && d.Value.Date <= FusoBrasilia.Hoje()))
            .WithMessage("A data da comunicação deve ficar entre a constatação e hoje.");
        RuleFor(x => x.Evidencia).Must(ExigenciasClienteAcesso.ArquivoValido).WithMessage(ExigenciasClienteAcesso.MensagemArquivo);
    }
}

public class SalvarDesvioExigenciaCommandHandler(IAppDbContext db) : IRequestHandler<SalvarDesvioExigenciaCommand, Guid>
{
    public async Task<Guid> Handle(SalvarDesvioExigenciaCommand r, CancellationToken ct)
    {
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        DesvioExigenciaCliente d;
        if (r.Id is { } id)
        {
            d = await db.DesviosExigenciaCliente.FirstOrDefaultAsync(x => x.Id == id && x.ObraId == r.ObraId, ct)
                ?? throw new KeyNotFoundException("Desvio não encontrado.");
            // Trocar a origem depois faria uma notificação virar "autodeclaração" isenta.
            if (d.Origem != r.Origem) throw new InvalidOperationException("A origem do desvio não pode ser trocada.");
        }
        else
            db.DesviosExigenciaCliente.Add(d = new DesvioExigenciaCliente { ObraId = r.ObraId, Origem = r.Origem });

        var notificado = r.Origem == OrigemDesvioCliente.Notificacao;
        d.Codigo = r.Codigo;
        d.Nivel = CatalogoInfracoesCliente.Obter(r.Codigo)!.Nivel ?? r.NivelComite!.Value;
        d.DataConstatacao = r.DataConstatacao.Date;
        d.Local = ExigenciasClienteAcesso.Texto(r.Local);
        d.Descricao = r.Descricao.Trim();
        d.MedidaImediata = ExigenciasClienteAcesso.Texto(r.MedidaImediata);
        d.DataNotificacao = notificado ? r.DataNotificacao?.Date : null;
        d.DataDefesa = notificado ? r.DataDefesa?.Date : null;
        d.Defesa = notificado ? ExigenciasClienteAcesso.Texto(r.Defesa) : null;
        d.Resultado = notificado ? r.Resultado : ResultadoDesvioCliente.EmAnalise;
        d.DataComunicacao = r.DataComunicacao?.Date;
        d.ComunicadoA = ExigenciasClienteAcesso.Texto(r.ComunicadoA);
        if (r.Evidencia is { } a) { d.EvidenciaNome = Path.GetFileName(a.Nome); d.EvidenciaContentType = a.ContentType; d.EvidenciaConteudo = a.Conteudo; }
        await db.SaveChangesAsync(ct);
        return d.Id;
    }
}

public record ExcluirDesvioExigenciaCommand(Guid Id) : IRequest;

public class ExcluirDesvioExigenciaCommandHandler(IAppDbContext db) : IRequestHandler<ExcluirDesvioExigenciaCommand>
{
    public async Task Handle(ExcluirDesvioExigenciaCommand r, CancellationToken ct)
    {
        var d = await db.DesviosExigenciaCliente.FirstOrDefaultAsync(x => x.Id == r.Id, ct) ?? throw new KeyNotFoundException("Desvio não encontrado.");
        d.Ativo = false;
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Download ----------
public record ObterArquivoExigenciaQuery(Guid Id, bool Desvio) : IRequest<ArquivoExigencia?>;

public class ObterArquivoExigenciaQueryHandler(IAppDbContext db) : IRequestHandler<ObterArquivoExigenciaQuery, ArquivoExigencia?>
{
    public async Task<ArquivoExigencia?> Handle(ObterArquivoExigenciaQuery r, CancellationToken ct) => r.Desvio
        ? await db.DesviosExigenciaCliente.Where(d => d.Id == r.Id && d.EvidenciaConteudo != null)
            .Select(d => new ArquivoExigencia(d.EvidenciaNome!, d.EvidenciaContentType!, d.EvidenciaConteudo!)).FirstOrDefaultAsync(ct)
        : await db.DocumentosExigenciaCliente.Where(d => d.Id == r.Id && d.ArquivoConteudo != null)
            .Select(d => new ArquivoExigencia(d.ArquivoNome!, d.ArquivoContentType!, d.ArquivoConteudo!)).FirstOrDefaultAsync(ct);
}
