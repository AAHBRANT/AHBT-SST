using System.Security.Cryptography;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Acidentes.Commands;

// Documentos anexos da ocorrência (10/12/2026, mockup aprovado).
// Antes da assinatura: anexa e remove. Depois: só acrescenta, com motivo, e nada sai.
// Anexar e remover vão para a trilha de auditoria e aparecem no Histórico do registro.
public static class DocumentosOcorrencia
{
    public const string AcaoAnexado = "Acidente.DocumentoAnexado";
    public const string AcaoRemovido = "Acidente.DocumentoRemovido";
    public const long TamanhoMaximo = 20L * 1024 * 1024;

    public static readonly IReadOnlySet<string> TiposPermitidos = new HashSet<string>
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    };

    public static string Rotulo(TipoDocumentoOcorrencia tipo) => tipo switch
    {
        TipoDocumentoOcorrencia.Vistoria => "Vistoria / inspeção",
        TipoDocumentoOcorrencia.AtaReuniao => "Ata de reunião",
        TipoDocumentoOcorrencia.Laudo => "Laudo / perícia",
        TipoDocumentoOcorrencia.BoletimOcorrencia => "Boletim de ocorrência",
        TipoDocumentoOcorrencia.DeclaracaoTestemunha => "Declaração de testemunha",
        TipoDocumentoOcorrencia.CroquiFoto => "Croqui / foto",
        _ => "Outro",
    };
}

public record AnexarDocumentoAcidenteCommand(
    Guid AcidenteId, TipoDocumentoOcorrencia Tipo, string NomeArquivo, string ContentType, byte[] Conteudo,
    string? Descricao, string? Motivo) : IRequest<Guid>;

public class AnexarDocumentoAcidenteCommandValidator : AbstractValidator<AnexarDocumentoAcidenteCommand>
{
    public AnexarDocumentoAcidenteCommandValidator()
    {
        RuleFor(x => x.AcidenteId).NotEmpty();
        RuleFor(x => x.Tipo).IsInEnum().WithMessage("Escolha o tipo do documento.");
        RuleFor(x => x.NomeArquivo).NotEmpty().MaximumLength(255);
        RuleFor(x => x.ContentType).Must(t => DocumentosOcorrencia.TiposPermitidos.Contains(t))
            .WithMessage("Envie PDF, imagem (JPG/PNG), Word (.docx) ou Excel (.xlsx).");
        RuleFor(x => x.Conteudo).NotEmpty().WithMessage("O arquivo está vazio.")
            .Must(b => b.Length <= DocumentosOcorrencia.TamanhoMaximo).WithMessage("O arquivo passa de 20 MB.")
            .Must((x, b) => ValidadorAssinaturaArquivo.AssinaturaConfere(b, x.ContentType))
            .WithMessage("O conteúdo do arquivo não confere com o tipo informado.");
        RuleFor(x => x.Descricao).MaximumLength(500);
        RuleFor(x => x.Motivo).MaximumLength(500);
    }
}

public class AnexarDocumentoAcidenteCommandHandler : IRequestHandler<AnexarDocumentoAcidenteCommand, Guid>
{
    private readonly IAppDbContext _db;
    private readonly IAuditoriaService _auditoria;
    private readonly ICurrentUserService _usuario;

    public AnexarDocumentoAcidenteCommandHandler(IAppDbContext db, IAuditoriaService auditoria, ICurrentUserService usuario)
    {
        _db = db;
        _auditoria = auditoria;
        _usuario = usuario;
    }

    public async Task<Guid> Handle(AnexarDocumentoAcidenteCommand request, CancellationToken ct)
    {
        var acidente = await _db.Acidentes.FirstOrDefaultAsync(a => a.Id == request.AcidenteId, ct)
            ?? throw new KeyNotFoundException("Ocorrência não encontrada.");

        var assinada = await AssinaturaOcorrencia.EstaAssinadaAsync(_db, acidente.Id, ct);
        var motivo = string.IsNullOrWhiteSpace(request.Motivo) ? null : request.Motivo.Trim();
        if (assinada && (motivo is null || motivo.Length < 10))
            throw new InvalidOperationException("A ocorrência já foi assinada: informe o motivo do complemento (mínimo 10 caracteres).");

        var hash = Convert.ToHexString(SHA256.HashData(request.Conteudo));
        var nome = Path.GetFileName(request.NomeArquivo.Trim());
        var documento = new AcidenteDocumento
        {
            AcidenteId = acidente.Id,
            Tipo = request.Tipo,
            NomeArquivo = nome,
            ContentType = request.ContentType,
            Tamanho = request.Conteudo.LongLength,
            Conteudo = request.Conteudo,
            HashSha256 = hash,
            Descricao = string.IsNullOrWhiteSpace(request.Descricao) ? null : request.Descricao.Trim(),
            AnexadoPorUsuarioId = _usuario.UsuarioId,
            AposAssinatura = assinada,
            MotivoAposAssinatura = assinada ? motivo : null,
        };
        _db.AcidentesDocumentos.Add(documento);

        await _auditoria.RegistrarAsync(DocumentosOcorrencia.AcaoAnexado, "Acidente", acidente.Id, _usuario.UsuarioId, null,
            new
            {
                Motivo = assinada ? motivo : null,
                Arquivo = nome,
                Tipo = DocumentosOcorrencia.Rotulo(request.Tipo),
                DocumentoId = documento.Id,
                HashSha256 = hash,
                AposAssinatura = assinada,
            }, ct);

        await _db.SaveChangesAsync(ct);
        return documento.Id;
    }
}

public record RemoverDocumentoAcidenteCommand(Guid DocumentoId) : IRequest;

public class RemoverDocumentoAcidenteCommandHandler : IRequestHandler<RemoverDocumentoAcidenteCommand>
{
    private readonly IAppDbContext _db;
    private readonly IAuditoriaService _auditoria;
    private readonly ICurrentUserService _usuario;

    public RemoverDocumentoAcidenteCommandHandler(IAppDbContext db, IAuditoriaService auditoria, ICurrentUserService usuario)
    {
        _db = db;
        _auditoria = auditoria;
        _usuario = usuario;
    }

    public async Task Handle(RemoverDocumentoAcidenteCommand request, CancellationToken ct)
    {
        var documento = await _db.AcidentesDocumentos.FirstOrDefaultAsync(d => d.Id == request.DocumentoId, ct)
            ?? throw new KeyNotFoundException("Documento não encontrado.");

        if (documento.AposAssinatura || await AssinaturaOcorrencia.EstaAssinadaAsync(_db, documento.AcidenteId, ct))
            throw new InvalidOperationException("A ocorrência já foi assinada: os documentos anexos não podem mais ser removidos.");

        documento.Ativo = false;
        await _auditoria.RegistrarAsync(DocumentosOcorrencia.AcaoRemovido, "Acidente", documento.AcidenteId, _usuario.UsuarioId, null,
            new { Arquivo = documento.NomeArquivo, Tipo = DocumentosOcorrencia.Rotulo(documento.Tipo), DocumentoId = documento.Id, documento.HashSha256 }, ct);
        await _db.SaveChangesAsync(ct);
    }
}

public record DocumentoAcidenteDto(
    Guid Id, int Tipo, string TipoRotulo, string NomeArquivo, string ContentType, long Tamanho, string? Descricao,
    string HashSha256, DateTime AnexadoEmUtc, string? AnexadoPor, bool AposAssinatura, string? MotivoAposAssinatura);

public record DocumentosAcidenteResultado(bool Assinada, List<DocumentoAcidenteDto> Documentos);

public record ListarDocumentosAcidenteQuery(Guid AcidenteId) : IRequest<DocumentosAcidenteResultado>;

public class ListarDocumentosAcidenteQueryHandler : IRequestHandler<ListarDocumentosAcidenteQuery, DocumentosAcidenteResultado>
{
    private readonly IAppDbContext _db;
    public ListarDocumentosAcidenteQueryHandler(IAppDbContext db) => _db = db;

    public async Task<DocumentosAcidenteResultado> Handle(ListarDocumentosAcidenteQuery request, CancellationToken ct)
    {
        var linhas = await (from d in _db.AcidentesDocumentos.AsNoTracking()
                            where d.AcidenteId == request.AcidenteId
                            join u in _db.Usuarios on d.AnexadoPorUsuarioId equals u.Id into us
                            from u in us.DefaultIfEmpty()
                            orderby d.CreatedAtUtc
                            select new
                            {
                                d.Id, d.Tipo, d.NomeArquivo, d.ContentType, d.Tamanho, d.Descricao, d.HashSha256,
                                d.CreatedAtUtc, Usuario = u != null ? u.Nome : null, d.AposAssinatura, d.MotivoAposAssinatura,
                            })
            .ToListAsync(ct);

        var assinada = await AssinaturaOcorrencia.EstaAssinadaAsync(_db, request.AcidenteId, ct);
        return new DocumentosAcidenteResultado(assinada, linhas.Select(l => new DocumentoAcidenteDto(
            l.Id, (int)l.Tipo, DocumentosOcorrencia.Rotulo(l.Tipo), l.NomeArquivo, l.ContentType, l.Tamanho, l.Descricao,
            l.HashSha256, DateTime.SpecifyKind(l.CreatedAtUtc, DateTimeKind.Utc), l.Usuario, l.AposAssinatura, l.MotivoAposAssinatura)).ToList());
    }
}

public record ArquivoDocumentoAcidente(byte[] Conteudo, string ContentType, string NomeArquivo);

public record ObterDocumentoAcidenteQuery(Guid DocumentoId) : IRequest<ArquivoDocumentoAcidente?>;

public class ObterDocumentoAcidenteQueryHandler : IRequestHandler<ObterDocumentoAcidenteQuery, ArquivoDocumentoAcidente?>
{
    private readonly IAppDbContext _db;
    public ObterDocumentoAcidenteQueryHandler(IAppDbContext db) => _db = db;

    public async Task<ArquivoDocumentoAcidente?> Handle(ObterDocumentoAcidenteQuery request, CancellationToken ct) =>
        await _db.AcidentesDocumentos.AsNoTracking()
            .Where(d => d.Id == request.DocumentoId)
            .Select(d => new ArquivoDocumentoAcidente(d.Conteudo, d.ContentType, d.NomeArquivo))
            .FirstOrDefaultAsync(ct);
}
