using System.Text.Json;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Terceirizados.Conformidade;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Terceirizados.Analista;

// Analista de Documentação de Terceirizados (decisões de 17/12/2026, docs/agente-documentacao/): um
// especialista único, rodando dentro do SST, que confere a documentação da empresa inteira (documentos da
// empresa + ASO, treinamentos e EPI de cada pessoa) e devolve Apta ou Não apta. Não apta = empresa
// bloqueada, salvo liberação por exceção. A conferência determinística (CalculadoraConformidadeEmpresa)
// continua sendo a base: a IA recebe esse resultado já calculado e os dados de cada ASO, e escreve o
// parecer com o motivo de cada pendência — não precisa adivinhar nada que o SST já sabe.

public interface IAnalistaDocumentacaoIa
{
    Task<ResultadoAnaliseIa> AnalisarAsync(EntradaAnaliseEmpresa entrada, CancellationToken ct);
}

public record EntradaAnaliseEmpresa(
    string RazaoSocial,
    string Cnpj,
    string Tipo,
    DateOnly DataReferencia,
    List<ObraAnalise> Obras,
    ConformidadeEmpresaDto Conformidade,
    List<PessoaAnalise> Pessoas);

public record ObraAnalise(string Nome, string? Cnae, int? GrauRisco);

public record PessoaAnalise(string Nome, string Cpf, string Funcao, List<AsoAnalise> Asos);

public record AsoAnalise(string Tipo, DateOnly DataExame, DateOnly DataValidade, string Resultado,
    string? MedicoNome, string? MedicoCrm, int Restricoes, bool TemArquivo);

// Nivel: "BLOQUEIA" ou "AVISO". Alvo: "empresa" ou "pessoa". Origem: "SST" (o G-RH entra quando a
// integração dos terceirizados existir).
public record PendenciaAnaliseDto(
    string Nivel,
    string Alvo,
    string? Pessoa,
    string? Cpf,
    string Documento,
    string Problema,
    string? Referencia,
    string Origem,
    bool ConferenciaHumana);

public record ResultadoAnaliseIa(string Parecer, string Resumo, List<PendenciaAnaliseDto> Pendencias);

public record ParecerEmpresaDto(
    Guid EmpresaId,
    string Parecer,
    string? Resumo,
    DateTime? ParecerEm,
    bool Bloqueada,
    bool LiberadaPorExcecao,
    string? LiberacaoExcecaoMotivo,
    string? LiberacaoExcecaoPor,
    DateOnly? LiberacaoExcecaoAte,
    List<PendenciaAnaliseDto> Pendencias);

internal static class ParecerEmpresaMapa
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ParecerEmpresaDto ParaDto(Domain.Entidades.Empresa e) => new(
        e.Id, e.Parecer.ToString(), e.ParecerResumo, e.ParecerEm, e.Bloqueada, e.LiberadaPorExcecao,
        e.LiberacaoExcecaoMotivo, e.LiberacaoExcecaoPor, e.LiberacaoExcecaoAte,
        string.IsNullOrWhiteSpace(e.ParecerPendenciasJson)
            ? new List<PendenciaAnaliseDto>()
            : JsonSerializer.Deserialize<List<PendenciaAnaliseDto>>(e.ParecerPendenciasJson, Json) ?? new());
}

// ---------- Consultar o parecer gravado ----------

public record ObterParecerEmpresaQuery(Guid EmpresaId) : IRequest<ParecerEmpresaDto?>;

public class ObterParecerEmpresaQueryHandler : IRequestHandler<ObterParecerEmpresaQuery, ParecerEmpresaDto?>
{
    private readonly IAppDbContext _db;
    public ObterParecerEmpresaQueryHandler(IAppDbContext db) => _db = db;

    public async Task<ParecerEmpresaDto?> Handle(ObterParecerEmpresaQuery request, CancellationToken ct)
    {
        var empresa = await _db.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == request.EmpresaId, ct);
        return empresa is null ? null : ParecerEmpresaMapa.ParaDto(empresa);
    }
}

// ---------- Analisar ----------

public record AnalisarEmpresaCommand(Guid EmpresaId) : IRequest<ParecerEmpresaDto>;

public class AnalisarEmpresaCommandHandler : IRequestHandler<AnalisarEmpresaCommand, ParecerEmpresaDto>
{
    private readonly IAppDbContext _db;
    private readonly IAnalistaDocumentacaoIa _ia;

    public AnalisarEmpresaCommandHandler(IAppDbContext db, IAnalistaDocumentacaoIa ia)
    {
        _db = db;
        _ia = ia;
    }

    public async Task<ParecerEmpresaDto> Handle(AnalisarEmpresaCommand request, CancellationToken ct)
    {
        var empresa = await _db.Empresas.FirstOrDefaultAsync(e => e.Id == request.EmpresaId, ct)
            ?? throw new KeyNotFoundException("Empresa não encontrada.");

        var conformidade = await CalculadoraConformidadeEmpresa.CalcularAsync(_db, empresa.Id, ct)
            ?? throw new KeyNotFoundException("Empresa não encontrada.");

        // Obras dos contratos vigentes: o grau de risco (CNAE) vem da obra, nunca digitado de novo.
        var obras = await _db.Contratos
            .Where(c => c.EmpresaId == empresa.Id && c.Status == StatusContrato.Validado)
            .Select(c => new ObraAnalise(c.Obra!.Nome, c.Obra.Cnae, c.Obra.GrauRisco))
            .Distinct()
            .ToListAsync(ct);

        // Mesmo critério de pessoas da CalculadoraConformidadeEmpresa: terceirizado da empresa em contrato vigente.
        // Prestador PJ: o próprio prestador está cadastrado como pessoa da empresa e também precisa de ASO.
        var pessoas = await _db.Trabalhadores
            .AsNoTracking()
            .Where(t => t.EmpresaId == empresa.Id
                && (t.Vinculo == TipoVinculo.Terceirizado || t.Vinculo == TipoVinculo.PrestadorServico)
                && t.Contrato != null && t.Contrato.Status == StatusContrato.Validado)
            .Select(t => new
            {
                t.Nome,
                t.Cpf,
                Funcao = t.Funcao != null ? t.Funcao.Nome : "",
                Asos = t.Asos
                    .OrderByDescending(a => a.DataExame)
                    .Take(3)
                    .Select(a => new
                    {
                        a.Tipo, a.DataExame, a.DataValidade, a.ResultadoStatus, a.MedicoNome, a.MedicoCrm,
                        Restricoes = a.Restricoes.Count,
                        TemArquivo = a.Evidencias.Any(),
                    })
                    .ToList(),
            })
            .ToListAsync(ct);

        var entrada = new EntradaAnaliseEmpresa(
            empresa.RazaoSocial,
            empresa.Cnpj,
            empresa.Tipo == TipoEmpresaTerceirizada.PrestadorPj ? "PRESTADOR_PJ" : "EMPREITEIRA",
            DateOnly.FromDateTime(DateTime.UtcNow),
            obras,
            conformidade,
            pessoas.Select(p => new PessoaAnalise(p.Nome, p.Cpf, p.Funcao, p.Asos.Select(a => new AsoAnalise(
                a.Tipo.ToString(), DateOnly.FromDateTime(a.DataExame), DateOnly.FromDateTime(a.DataValidade),
                a.ResultadoStatus.ToString(), a.MedicoNome, a.MedicoCrm, a.Restricoes, a.TemArquivo)).ToList())).ToList());

        var resultado = await _ia.AnalisarAsync(entrada, ct);

        // A regra do parecer não fica só com a IA: qualquer pendência que bloqueia torna a empresa Não apta.
        var pendencias = resultado.Pendencias ?? new List<PendenciaAnaliseDto>();
        var naoApta = pendencias.Any(p => p.Nivel == "BLOQUEIA") || resultado.Parecer == "NAO_APTA";

        empresa.Parecer = naoApta ? ParecerEmpresa.NaoApta : ParecerEmpresa.Apta;
        empresa.ParecerResumo = Limitar(resultado.Resumo, 2000);
        empresa.ParecerPendenciasJson = JsonSerializer.Serialize(pendencias, ParecerEmpresaMapa.Json);
        empresa.ParecerEm = DateTime.UtcNow;
        // Nova análise Apta encerra a exceção; Não apta mantém a exceção que estiver vigente.
        if (!naoApta) LimparExcecao(empresa);

        await _db.SaveChangesAsync(ct);
        return ParecerEmpresaMapa.ParaDto(empresa);
    }

    internal static void LimparExcecao(Domain.Entidades.Empresa e)
    {
        e.LiberadaPorExcecao = false;
        e.LiberacaoExcecaoMotivo = null;
        e.LiberacaoExcecaoPor = null;
        e.LiberacaoExcecaoEm = null;
        e.LiberacaoExcecaoAte = null;
    }

    private static string? Limitar(string? texto, int max) =>
        texto is null || texto.Length <= max ? texto : texto[..max];
}

// ---------- Liberar por exceção ----------

public record LiberarEmpresaPorExcecaoCommand(Guid EmpresaId, string Motivo, DateOnly? Ate) : IRequest<ParecerEmpresaDto>;

public class LiberarEmpresaPorExcecaoCommandValidator : AbstractValidator<LiberarEmpresaPorExcecaoCommand>
{
    public LiberarEmpresaPorExcecaoCommandValidator()
    {
        RuleFor(x => x.EmpresaId).NotEmpty();
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("Informe o motivo da liberação.").MaximumLength(1000);
    }
}

public class LiberarEmpresaPorExcecaoCommandHandler : IRequestHandler<LiberarEmpresaPorExcecaoCommand, ParecerEmpresaDto>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _usuario;

    public LiberarEmpresaPorExcecaoCommandHandler(IAppDbContext db, ICurrentUserService usuario)
    {
        _db = db;
        _usuario = usuario;
    }

    public async Task<ParecerEmpresaDto> Handle(LiberarEmpresaPorExcecaoCommand request, CancellationToken ct)
    {
        var empresa = await _db.Empresas.FirstOrDefaultAsync(e => e.Id == request.EmpresaId, ct)
            ?? throw new KeyNotFoundException("Empresa não encontrada.");
        if (empresa.Parecer != ParecerEmpresa.NaoApta)
            throw new InvalidOperationException("Só uma empresa Não apta pode ser liberada por exceção.");

        var nome = _usuario.UsuarioId is { } id
            ? await _db.Usuarios.Where(u => u.Id == id).Select(u => u.Nome).FirstOrDefaultAsync(ct)
            : null;

        empresa.LiberadaPorExcecao = true;
        empresa.LiberacaoExcecaoMotivo = request.Motivo.Trim();
        empresa.LiberacaoExcecaoPor = nome ?? "Usuário não identificado";
        empresa.LiberacaoExcecaoEm = DateTime.UtcNow;
        empresa.LiberacaoExcecaoAte = request.Ate;

        await _db.SaveChangesAsync(ct);
        return ParecerEmpresaMapa.ParaDto(empresa);
    }
}

public record CancelarLiberacaoExcecaoCommand(Guid EmpresaId) : IRequest<ParecerEmpresaDto>;

public class CancelarLiberacaoExcecaoCommandHandler : IRequestHandler<CancelarLiberacaoExcecaoCommand, ParecerEmpresaDto>
{
    private readonly IAppDbContext _db;
    public CancelarLiberacaoExcecaoCommandHandler(IAppDbContext db) => _db = db;

    public async Task<ParecerEmpresaDto> Handle(CancelarLiberacaoExcecaoCommand request, CancellationToken ct)
    {
        var empresa = await _db.Empresas.FirstOrDefaultAsync(e => e.Id == request.EmpresaId, ct)
            ?? throw new KeyNotFoundException("Empresa não encontrada.");
        AnalisarEmpresaCommandHandler.LimparExcecao(empresa);
        await _db.SaveChangesAsync(ct);
        return ParecerEmpresaMapa.ParaDto(empresa);
    }
}
