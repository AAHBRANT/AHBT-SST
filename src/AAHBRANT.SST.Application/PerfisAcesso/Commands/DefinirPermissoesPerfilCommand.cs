using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.PerfisAcesso.Commands;

// Endpoint da "Matriz de Permissões": substitui de uma vez todas as concessões do perfil
// pela lista enviada (grid de checkboxes Permissao x Escopo no frontend salva em um único POST).
// Dupla validação do usuário (Módulo+Ação, aqui = Permissao.Codigo, E Escopo) é o que cada
// linha desta matriz representa; o enforcement real por requisição fica no IAuthorizationHandler
// de obra-escopo (docs/RBAC-Matrix.md §4), que ainda depende do Entra ID SSO estar provisionado.
public record ItemPermissaoPerfil(Guid PermissaoId, EscopoAcesso Escopo, bool Permitido);

public record DefinirPermissoesPerfilCommand(
    Guid PerfilAcessoId,
    List<ItemPermissaoPerfil> Itens,
    // Preenchidos SEMPRE pelo controller a partir do token (nunca do corpo), mesmo padrão de
    // AtribuirPerfilObraCommand. Auditoria 10/12/2026: sem isto, quem tinha
    // perfilacesso:gerenciar_permissoes editava qualquer perfil — inclusive o próprio e o Administrador.
    string? SolicitanteAzureAdObjectId = null,
    bool AutenticacaoHabilitada = false) : IRequest;

public class DefinirPermissoesPerfilCommandValidator : AbstractValidator<DefinirPermissoesPerfilCommand>
{
    public DefinirPermissoesPerfilCommandValidator()
    {
        RuleFor(x => x.PerfilAcessoId).NotEmpty();
        RuleForEach(x => x.Itens).ChildRules(item =>
        {
            item.RuleFor(i => i.PermissaoId).NotEmpty();
        });
    }
}

public class DefinirPermissoesPerfilCommandHandler : IRequestHandler<DefinirPermissoesPerfilCommand>
{
    private readonly IAppDbContext _db;
    private readonly IAcessoPorObraService _acesso;
    private readonly ICurrentUserService _usuarioAtual;
    private readonly IAuditoriaService _auditoria;
    private readonly ILogger<DefinirPermissoesPerfilCommandHandler> _logger;

    public DefinirPermissoesPerfilCommandHandler(
        IAppDbContext db,
        IAcessoPorObraService acesso,
        ICurrentUserService usuarioAtual,
        IAuditoriaService auditoria,
        ILogger<DefinirPermissoesPerfilCommandHandler> logger)
    {
        _db = db;
        _acesso = acesso;
        _usuarioAtual = usuarioAtual;
        _auditoria = auditoria;
        _logger = logger;
    }

    public async Task Handle(DefinirPermissoesPerfilCommand request, CancellationToken ct)
    {
        var perfil = await _db.PerfisAcesso.FirstOrDefaultAsync(p => p.Id == request.PerfilAcessoId, ct)
            ?? throw new KeyNotFoundException($"Perfil de acesso {request.PerfilAcessoId} não encontrado.");

        // IgnoreQueryFilters: RemoveRange nunca exclui fisicamente (AplicarAuditoria em
        // SstDbContext converte em soft-delete), então uma linha já salva antes continua
        // ocupando o índice único mesmo com Ativo=false. Sem enxergar essas linhas aqui,
        // reenviar uma permissão já concedida (o normal no "substituir tudo" da matriz)
        // tentaria inserir de novo a mesma combinação e violaria o índice único.
        var existentes = await _db.PerfisAcessoPermissoes
            .IgnoreQueryFilters()
            .Where(pp => pp.PerfilAcessoId == request.PerfilAcessoId)
            .ToListAsync(ct);

        var existentesPorChave = existentes.ToDictionary(pp => (pp.PermissaoId, pp.Escopo));
        var chavesRecebidas = request.Itens.Select(i => (i.PermissaoId, i.Escopo)).ToHashSet();

        // Concessões novas: marcadas como permitidas agora e que não estavam permitidas antes.
        // Reenviar o que o perfil já tinha (o normal no "substituir tudo" da matriz) não conta.
        var adicionados = request.Itens
            .Where(i => i.Permitido
                && !(existentesPorChave.TryGetValue((i.PermissaoId, i.Escopo), out var e) && e.Ativo && e.Permitido))
            .ToList();

        // Mesma regra de AtribuirPerfilObra: com a autenticação desligada (desenvolvimento) o
        // servidor não distingue usuários, então não se aplica.
        if (request.AutenticacaoHabilitada)
            await GarantirPodeEditarAsync(request, perfil, adicionados, ct);

        foreach (var item in request.Itens)
        {
            if (existentesPorChave.TryGetValue((item.PermissaoId, item.Escopo), out var existente))
            {
                existente.Permitido = item.Permitido;
                existente.Ativo = true;
            }
            else
            {
                _db.PerfisAcessoPermissoes.Add(new PerfilAcessoPermissao
                {
                    PerfilAcessoId = request.PerfilAcessoId,
                    PermissaoId = item.PermissaoId,
                    Escopo = item.Escopo,
                    Permitido = item.Permitido
                });
            }
        }

        var paraRemover = existentes.Where(pp => pp.Ativo && !chavesRecebidas.Contains((pp.PermissaoId, pp.Escopo)));
        var removidos = paraRemover.ToList();
        _db.PerfisAcessoPermissoes.RemoveRange(removidos);

        await _auditoria.RegistrarAsync("PerfilAcesso.PermissoesDefinidas", nameof(PerfilAcesso), perfil.Id,
            _usuarioAtual.UsuarioId, null,
            new
            {
                Perfil = perfil.Nome,
                Adicionadas = adicionados.Select(i => new { i.PermissaoId, i.Escopo }),
                Removidas = removidos.Select(r => new { r.PermissaoId, r.Escopo }),
                TotalItens = request.Itens.Count,
                request.SolicitanteAzureAdObjectId
            }, ct);

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Permissões do perfil {Perfil} ({PerfilAcessoId}) definidas por {SolicitanteUsuarioId} ({SolicitanteOid}): {Adicionadas} adicionada(s), {Removidas} removida(s), {Total} item(ns) enviados",
            perfil.Nome, perfil.Id, _usuarioAtual.UsuarioId, request.SolicitanteAzureAdObjectId,
            adicionados.Count, removidos.Count, request.Itens.Count);
    }

    // Anti-escalada (auditoria 10/12/2026). Administrador passa por tudo. Os demais:
    //  - não editam o perfil Administrador;
    //  - não editam perfil que eles mesmos possuem (senão se dariam qualquer permissão);
    //  - não concedem permissão que eles mesmos não têm — e coluna "Global" da matriz só para
    //    quem tem aquela permissão com alcance global (ver AcessoPorObraService).
    private async Task GarantirPodeEditarAsync(
        DefinirPermissoesPerfilCommand request, PerfilAcesso perfil, List<ItemPermissaoPerfil> adicionados, CancellationToken ct)
    {
        var solicitante = request.SolicitanteAzureAdObjectId;
        if (await SolicitanteEhAdministrador.VerificarAsync(_db, solicitante, ct))
            return;

        if (perfil.Tipo == TipoPerfilAcesso.Administrador)
            Negar(request, "o perfil Administrador só pode ser editado por Administrador");

        var possuiOPerfil = !string.IsNullOrWhiteSpace(solicitante)
            && await _db.UsuariosPerfilObra.AnyAsync(v => v.Ativo && v.PerfilAcessoId == perfil.Id
                && v.Usuario != null && v.Usuario.AzureAdObjectId == solicitante, ct);
        if (possuiOPerfil)
            Negar(request, "não é permitido editar um perfil que você mesmo possui");

        if (adicionados.Count == 0) return;

        var ids = adicionados.Select(i => i.PermissaoId).Distinct().ToList();
        var codigos = await _db.Permissoes.IgnoreQueryFilters()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Codigo, ct);

        foreach (var item in adicionados)
        {
            if (!codigos.TryGetValue(item.PermissaoId, out var codigo))
                Negar(request, "permissão inexistente");

            var escopo = await _acesso.ObterEscopoAsync(solicitante, codigo!, ct);
            if (!escopo.TemPermissao)
                Negar(request, $"você não pode conceder a permissão '{codigo}', que você mesmo não tem");

            if (item.Escopo == EscopoAcesso.Global && !escopo.Global)
                Negar(request, $"você não pode conceder a permissão '{codigo}' com alcance Global, que você mesmo não tem");
        }
    }

    private void Negar(DefinirPermissoesPerfilCommand request, string motivo)
    {
        _logger.LogWarning(
            "Edição de permissões negada ({Motivo}): solicitante {SolicitanteUsuarioId} ({SolicitanteOid}) -> perfil {PerfilAcessoId}",
            motivo, _usuarioAtual.UsuarioId, request.SolicitanteAzureAdObjectId, request.PerfilAcessoId);
        throw new AcessoNegadoException($"Você não tem permissão para esta alteração de perfil: {motivo}.");
    }
}
