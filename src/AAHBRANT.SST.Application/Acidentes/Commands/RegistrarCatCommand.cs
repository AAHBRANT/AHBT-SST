using AAHBRANT.SST.Application.Acidentes.RelatoIa;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Acidentes.Commands;

// "Registrar CAT emitida" (prazo da CAT, 09/12/2026): número, data/hora de emissão, tipo e comprovante em PDF.
// Comprovante obrigatório no primeiro registro; ao corrigir dados, pode manter o que já está anexado.
// Emissão depois do prazo exige o motivo do atraso (registro para auditoria).
public record RegistrarCatCommand(
    Guid AcidenteId,
    string NumeroCat,
    DateTime DataEmissao,
    TipoCat Tipo,
    string? MotivoAtraso,
    byte[]? Comprovante,
    string? ComprovanteContentType,
    string? ComprovanteNome) : IRequest;

public class RegistrarCatCommandValidator : AbstractValidator<RegistrarCatCommand>
{
    public const int TamanhoMaximoComprovante = 5 * 1024 * 1024;

    public RegistrarCatCommandValidator()
    {
        RuleFor(x => x.AcidenteId).NotEmpty();
        RuleFor(x => x.NumeroCat).NotEmpty().WithMessage("Informe o número da CAT.").MaximumLength(50);
        RuleFor(x => x.Tipo).IsInEnum();
        RuleFor(x => x.MotivoAtraso).MaximumLength(500);
        RuleFor(x => x.DataEmissao).Must(d => d <= CalendarioObra.AgoraEmBrasilia().AddMinutes(5))
            .WithMessage("A data de emissão não pode estar no futuro.");
        When(x => x.Comprovante is not null, () =>
        {
            RuleFor(x => x.ComprovanteContentType).Equal("application/pdf").WithMessage("O comprovante deve ser um PDF.");
            RuleFor(x => x.Comprovante!).NotEmpty()
                .Must(b => b.Length <= TamanhoMaximoComprovante).WithMessage("O comprovante deve ter até 5 MB.")
                .Must(b => ValidadorAssinaturaArquivo.AssinaturaConfere(b, "application/pdf")).WithMessage("O arquivo enviado não é um PDF válido.");
        });
    }
}

public class RegistrarCatCommandHandler : IRequestHandler<RegistrarCatCommand>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _usuario;

    public RegistrarCatCommandHandler(IAppDbContext db, ICurrentUserService usuario)
    {
        _db = db;
        _usuario = usuario;
    }

    public async Task Handle(RegistrarCatCommand request, CancellationToken ct)
    {
        var acidente = await _db.Acidentes.FirstOrDefaultAsync(a => a.Id == request.AcidenteId, ct)
            ?? throw new KeyNotFoundException("Ocorrência não encontrada.");
        if (acidente.Status == StatusAcidente.Concluido)
            throw new InvalidOperationException("A ocorrência já foi concluída; a CAT não pode mais ser alterada.");

        var temEnvolvido = acidente.TrabalhadorId.HasValue
            || await _db.AcidentesEnvolvidos.AnyAsync(e => e.AcidenteId == acidente.Id && e.Papel == PapelEnvolvido.Envolvido, ct);
        if (!PrazoCatAcidente.ExigeCat(acidente.Tipo, temEnvolvido))
            throw new InvalidOperationException("Esta ocorrência não exige CAT (só acidente ou doença ocupacional com funcionário envolvido).");

        if (request.DataEmissao.Date < acidente.Data.Date)
            throw new InvalidOperationException("A data de emissão não pode ser anterior à data do acidente.");

        var foraDoPrazo = request.DataEmissao.Date > PrazoCatAcidente.PrazoFinal(acidente.Data, acidente.Gravidade);
        var motivo = string.IsNullOrWhiteSpace(request.MotivoAtraso) ? null : request.MotivoAtraso.Trim();
        if (foraDoPrazo && motivo is null)
            throw new InvalidOperationException("A CAT foi emitida depois do prazo: informe o motivo do atraso.");

        var comprovanteAtual = await _db.AcidentesCatComprovantes.FirstOrDefaultAsync(c => c.AcidenteId == acidente.Id, ct);
        if (request.Comprovante is null && comprovanteAtual is null)
            throw new InvalidOperationException("Anexe o comprovante da CAT em PDF.");

        if (request.Comprovante is not null)
        {
            if (comprovanteAtual is not null) comprovanteAtual.Ativo = false;
            _db.AcidentesCatComprovantes.Add(new AcidenteCatComprovante
            {
                AcidenteId = acidente.Id,
                Conteudo = request.Comprovante,
                ContentType = "application/pdf",
                NomeArquivo = string.IsNullOrWhiteSpace(request.ComprovanteNome) ? "comprovante-cat.pdf" : request.ComprovanteNome.Trim()[..Math.Min(200, request.ComprovanteNome.Trim().Length)],
            });
        }

        acidente.NumeroCat = request.NumeroCat.Trim();
        acidente.DataEmissaoCat = request.DataEmissao;
        acidente.TipoCat = request.Tipo;
        acidente.MotivoAtrasoCat = foraDoPrazo ? motivo : null;
        acidente.CatRegistradaPorUsuarioId = _usuario.UsuarioId;
        await _db.SaveChangesAsync(ct);
    }
}

public record ComprovanteCatDto(byte[] Conteudo, string ContentType, string NomeArquivo);

public record ObterComprovanteCatQuery(Guid AcidenteId) : IRequest<ComprovanteCatDto?>;

public class ObterComprovanteCatQueryHandler : IRequestHandler<ObterComprovanteCatQuery, ComprovanteCatDto?>
{
    private readonly IAppDbContext _db;
    public ObterComprovanteCatQueryHandler(IAppDbContext db) => _db = db;

    public async Task<ComprovanteCatDto?> Handle(ObterComprovanteCatQuery request, CancellationToken ct)
        => await _db.AcidentesCatComprovantes.AsNoTracking()
            .Where(c => c.AcidenteId == request.AcidenteId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => new ComprovanteCatDto(c.Conteudo, c.ContentType, c.NomeArquivo))
            .FirstOrDefaultAsync(ct);
}
