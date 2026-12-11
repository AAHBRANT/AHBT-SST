using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Usuarios.Commands;

// Vínculo Usuário x Perfil x Obra (ObraId nulo = perfil de escopo Global/Unidade, não restrito
// a uma obra). É esta tabela — não o token do Entra ID — que resolve o escopo por obra
// (docs/RBAC-Matrix.md §4: "o `roles` do JWT resolve o perfil; UsuarioPerfilObra resolve o escopo").
public record AtribuirPerfilObraCommand(
    Guid UsuarioId,
    Guid PerfilAcessoId,
    Guid? ObraId,
    // Preenchidos SEMPRE pelo controller a partir do token (nunca confiar no corpo da requisição):
    // quem está concedendo o perfil e se a autenticação Entra ID está ligada. Auditoria 06/10/2026
    // (A1): sem isto, qualquer detentor de usuario:editar atribuía o perfil Administrador a si mesmo.
    string? SolicitanteAzureAdObjectId = null,
    bool AutenticacaoHabilitada = false) : IRequest<Guid>;

public class AtribuirPerfilObraCommandValidator : AbstractValidator<AtribuirPerfilObraCommand>
{
    public AtribuirPerfilObraCommandValidator()
    {
        RuleFor(x => x.UsuarioId).NotEmpty();
        RuleFor(x => x.PerfilAcessoId).NotEmpty();
    }
}

public class AtribuirPerfilObraCommandHandler : IRequestHandler<AtribuirPerfilObraCommand, Guid>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _usuarioAtual;
    private readonly IAuditoriaService _auditoria;
    private readonly ILogger<AtribuirPerfilObraCommandHandler> _logger;

    public AtribuirPerfilObraCommandHandler(
        IAppDbContext db,
        ICurrentUserService usuarioAtual,
        IAuditoriaService auditoria,
        ILogger<AtribuirPerfilObraCommandHandler> logger)
    {
        _db = db;
        _usuarioAtual = usuarioAtual;
        _auditoria = auditoria;
        _logger = logger;
    }

    public async Task<Guid> Handle(AtribuirPerfilObraCommand request, CancellationToken ct)
    {
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Id == request.UsuarioId, ct)
            ?? throw new KeyNotFoundException($"Usuário {request.UsuarioId} não encontrado.");

        var perfil = await _db.PerfisAcesso.FirstOrDefaultAsync(p => p.Id == request.PerfilAcessoId, ct)
            ?? throw new KeyNotFoundException($"Perfil de acesso {request.PerfilAcessoId} não encontrado.");

        if (request.ObraId.HasValue
            && !await _db.Obras.AnyAsync(o => o.Id == request.ObraId.Value, ct))
            throw new KeyNotFoundException($"Obra {request.ObraId} não encontrada.");

        // Com a autenticação ligada, só Administrador concede o perfil Administrador, e ninguém
        // (exceto Administrador) concede perfil a si mesmo. Com ela desligada (desenvolvimento) o
        // servidor não distingue usuários, então a regra não se aplica — mesmo comportamento de
        // PermissaoAuthorizationHandler.
        if (request.AutenticacaoHabilitada)
        {
            var solicitante = request.SolicitanteAzureAdObjectId;
            var ehAdministrador = await SolicitanteEhAdministrador.VerificarAsync(_db, solicitante, ct);

            if (!ehAdministrador)
            {
                if (perfil.Tipo == TipoPerfilAcesso.Administrador)
                    Negar(request, "perfil Administrador só pode ser concedido por Administrador");

                if (!string.IsNullOrWhiteSpace(solicitante) && usuario.AzureAdObjectId == solicitante)
                    Negar(request, "não é permitido conceder perfil a si mesmo");

                // Escopo de quem concede (auditoria 10/12/2026): só se concede o alcance que já se
                // tem. ICurrentUserService já vem resolvido pelo EscopoPorObraMiddleware com o
                // alcance da própria permissão usuario:editar — quem edita usuários só na Obra A não
                // dá acesso global (ObraId nulo) nem acesso à Obra B a ninguém.
                if (!request.ObraId.HasValue && !_usuarioAtual.TemAcessoGlobal)
                    Negar(request, "escopo global só pode ser concedido por quem tem escopo global");

                if (request.ObraId.HasValue && !_usuarioAtual.TemAcessoGlobal
                    && !_usuarioAtual.ObrasPermitidas.Contains(request.ObraId.Value))
                    Negar(request, "obra fora do escopo de quem concede");
            }
        }

        // IgnoreQueryFilters: a remoção é soft-delete, mas o índice único (Usuario, Perfil, Obra)
        // continua valendo para a linha removida. Sem enxergá-la, reatribuir um perfil já removido
        // violava o índice e virava "erro inesperado" (500).
        var existente = await _db.UsuariosPerfilObra
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x => x.UsuarioId == request.UsuarioId
                  && x.PerfilAcessoId == request.PerfilAcessoId
                  && x.ObraId == request.ObraId, ct);

        if (existente is not null)
        {
            if (existente.Ativo)
                throw new InvalidOperationException("Este usuário já possui este perfil neste escopo de obra.");

            existente.Ativo = true;
            await RegistrarAuditoriaAsync(existente.Id, request, perfil, ct);
            await _db.SaveChangesAsync(ct);
            return existente.Id;
        }

        var vinculo = new UsuarioPerfilObra
        {
            UsuarioId = request.UsuarioId,
            PerfilAcessoId = request.PerfilAcessoId,
            ObraId = request.ObraId
        };

        _db.UsuariosPerfilObra.Add(vinculo);
        await RegistrarAuditoriaAsync(vinculo.Id, request, perfil, ct);
        await _db.SaveChangesAsync(ct);
        return vinculo.Id;
    }

    private void Negar(AtribuirPerfilObraCommand request, string motivo)
    {
        _logger.LogWarning(
            "Atribuição de perfil negada ({Motivo}): solicitante {SolicitanteUsuarioId} ({SolicitanteOid}) -> usuário {UsuarioId}, perfil {PerfilAcessoId}, obra {ObraId}",
            motivo, _usuarioAtual.UsuarioId, request.SolicitanteAzureAdObjectId, request.UsuarioId, request.PerfilAcessoId, request.ObraId);
        throw new AcessoNegadoException($"Você não tem permissão para esta atribuição de perfil: {motivo}.");
    }

    // Grava na TrilhaAuditoria (mesma transação da mudança: RegistrarAsync só faz Add) e no log.
    private async Task RegistrarAuditoriaAsync(Guid vinculoId, AtribuirPerfilObraCommand request, PerfilAcesso perfil, CancellationToken ct)
    {
        await _auditoria.RegistrarAsync("UsuarioPerfilObra.Atribuido", nameof(UsuarioPerfilObra), vinculoId,
            _usuarioAtual.UsuarioId, null,
            new
            {
                request.UsuarioId,
                request.PerfilAcessoId,
                Perfil = perfil.Nome,
                request.ObraId,
                SolicitanteAzureAdObjectId = request.SolicitanteAzureAdObjectId
            }, ct);

        _logger.LogInformation(
            "Perfil atribuído: solicitante {SolicitanteUsuarioId} ({SolicitanteOid}) concedeu o perfil {Perfil} ({PerfilAcessoId}) ao usuário {UsuarioId} no escopo {ObraId}",
            _usuarioAtual.UsuarioId, request.SolicitanteAzureAdObjectId, perfil.Nome, perfil.Id, request.UsuarioId,
            request.ObraId?.ToString() ?? "global");
    }
}
