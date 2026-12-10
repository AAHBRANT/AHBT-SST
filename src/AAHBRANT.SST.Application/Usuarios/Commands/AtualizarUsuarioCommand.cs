using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Usuarios.Commands;

public record AtualizarUsuarioCommand(
    Guid Id,
    string Nome,
    StatusUsuario Status,
    Guid? TrabalhadorId,
    // WhatsApp no perfil (10/12/2026). Nulo/vazio = sem WhatsApp. AutorizaWhatsApp: autorização LGPD.
    string? WhatsApp = null,
    bool AutorizaWhatsApp = false) : IRequest;

public class AtualizarUsuarioCommandValidator : AbstractValidator<AtualizarUsuarioCommand>
{
    public AtualizarUsuarioCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(200);
        RuleFor(x => x.WhatsApp)
            .Must(w => string.IsNullOrWhiteSpace(w) || TelefoneWhatsApp.EhValido(w))
            .WithMessage("WhatsApp inválido: informe DDD + número, ex.: (83) 99999-9999.");
    }
}

public class AtualizarUsuarioCommandHandler : IRequestHandler<AtualizarUsuarioCommand>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService? _usuarioAtual;

    public AtualizarUsuarioCommandHandler(IAppDbContext db, ICurrentUserService? usuarioAtual = null)
    {
        _db = db;
        _usuarioAtual = usuarioAtual;
    }

    public async Task Handle(AtualizarUsuarioCommand request, CancellationToken ct)
    {
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Id == request.Id, ct)
            ?? throw new KeyNotFoundException($"Usuário {request.Id} não encontrado.");

        usuario.Nome = request.Nome;
        usuario.Status = request.Status;
        usuario.TrabalhadorId = request.TrabalhadorId;

        var whatsapp = TelefoneWhatsApp.Normalizar(request.WhatsApp);
        if (whatsapp != usuario.WhatsApp)
        {
            // Número novo: a autorização antiga não vale para ele.
            usuario.WhatsApp = whatsapp;
            usuario.ConsentimentoWhatsAppEm = null;
            usuario.ConsentimentoWhatsAppRegistradoPor = null;
        }
        if (whatsapp is null || !request.AutorizaWhatsApp)
        {
            usuario.ConsentimentoWhatsAppEm = null;
            usuario.ConsentimentoWhatsAppRegistradoPor = null;
        }
        else if (usuario.ConsentimentoWhatsAppEm is null)
        {
            usuario.ConsentimentoWhatsAppEm = DateTime.UtcNow;
            var quem = _usuarioAtual?.UsuarioId is { } uid
                ? await _db.Usuarios.Where(u => u.Id == uid).Select(u => u.Nome).FirstOrDefaultAsync(ct)
                : null;
            usuario.ConsentimentoWhatsAppRegistradoPor = quem ?? "Administração";
        }

        await _db.SaveChangesAsync(ct);
    }
}
