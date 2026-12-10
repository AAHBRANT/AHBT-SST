using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.EnviosDocumento;

// Contatos fixos da obra (Gestor, Engenheiro de produção, Engenheiro e Técnico de segurança, Encarregado,
// Cliente/Fiscal) que recebem documentos.

public record ContatoObraDto(
    Guid Id,
    Guid ObraId,
    PapelContatoObra Papel,
    string Nome,
    string? Cargo,
    string? WhatsApp,
    string? Email,
    bool RecebeOcorrencias,
    bool RecebeRelatorios,
    bool RecebeDds,
    bool RecebeInspecoes,
    CanalPreferidoContato CanalPreferido,
    string? SubstitutoNome,
    string? SubstitutoWhatsApp,
    string? SubstitutoEmail,
    DateTime? ConsentimentoWhatsAppEm,
    string? ConsentimentoWhatsAppRegistradoPor);

internal static class ContatoObraMapeamento
{
    public static ContatoObraDto ParaDto(ContatoObra c) => new(c.Id, c.ObraId, c.Papel, c.Nome, c.Cargo, c.WhatsApp, c.Email,
        c.RecebeOcorrencias, c.RecebeRelatorios, c.RecebeDds, c.RecebeInspecoes, c.CanalPreferido,
        c.SubstitutoNome, c.SubstitutoWhatsApp, c.SubstitutoEmail, c.ConsentimentoWhatsAppEm, c.ConsentimentoWhatsAppRegistradoPor);
}

public record ListarContatosObraQuery(Guid ObraId) : IRequest<List<ContatoObraDto>>;

public class ListarContatosObraQueryHandler : IRequestHandler<ListarContatosObraQuery, List<ContatoObraDto>>
{
    private readonly IAppDbContext _db;

    public ListarContatosObraQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<ContatoObraDto>> Handle(ListarContatosObraQuery request, CancellationToken ct)
    {
        if (!await _db.Obras.AnyAsync(o => o.Id == request.ObraId, ct))
            throw new KeyNotFoundException($"Obra {request.ObraId} não encontrada.");
        var contatos = await _db.ContatosObra.AsNoTracking()
            .Where(c => c.ObraId == request.ObraId)
            .OrderBy(c => c.Papel)
            .ToListAsync(ct);
        return contatos.Select(ContatoObraMapeamento.ParaDto).ToList();
    }
}

// Sugestões vindas do perfil de acesso: quem tem perfil vinculado a ESTA obra (vínculo explícito, não
// global) já aparece no slot do papel correspondente, para o cadastro puxar nome e e-mail. O WhatsApp
// não existe no cadastro de usuário e continua sendo digitado (com o consentimento da pessoa).
public record SugestaoContatoObraDto(PapelContatoObra Papel, Guid UsuarioId, string Nome, string Email, string Cargo);

public record ListarSugestoesContatoObraQuery(Guid ObraId) : IRequest<List<SugestaoContatoObraDto>>;

public class ListarSugestoesContatoObraQueryHandler : IRequestHandler<ListarSugestoesContatoObraQuery, List<SugestaoContatoObraDto>>
{
    private static readonly Dictionary<TipoPerfilAcesso, (PapelContatoObra Papel, string Cargo)> Mapa = new()
    {
        [TipoPerfilAcesso.GestorDeObra] = (PapelContatoObra.Gestor, "Gestor da obra"),
        [TipoPerfilAcesso.EngenheiroSeguranca] = (PapelContatoObra.EngenheiroSeguranca, "Engenheiro de Segurança do Trabalho"),
        [TipoPerfilAcesso.TecnicoSeguranca] = (PapelContatoObra.TecnicoSeguranca, "Técnico de Segurança do Trabalho"),
        [TipoPerfilAcesso.Encarregado] = (PapelContatoObra.Encarregado, "Encarregado"),
    };

    private readonly IAppDbContext _db;

    public ListarSugestoesContatoObraQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<SugestaoContatoObraDto>> Handle(ListarSugestoesContatoObraQuery request, CancellationToken ct)
    {
        var tipos = Mapa.Keys.Cast<TipoPerfilAcesso?>().ToList();
        var vinculos = await _db.UsuariosPerfilObra.AsNoTracking()
            .Where(v => v.ObraId == request.ObraId)
            .Where(v => tipos.Contains(v.PerfilAcesso!.Tipo))
            .Where(v => v.Usuario!.Status == StatusUsuario.Ativo)
            .Select(v => new { v.UsuarioId, v.Usuario!.Nome, v.Usuario.Email, Tipo = v.PerfilAcesso!.Tipo!.Value })
            .ToListAsync(ct);
        return vinculos
            .Select(v => new SugestaoContatoObraDto(Mapa[v.Tipo].Papel, v.UsuarioId, v.Nome, v.Email, Mapa[v.Tipo].Cargo))
            .DistinctBy(s => (s.Papel, s.UsuarioId))
            .OrderBy(s => s.Papel).ThenBy(s => s.Nome)
            .ToList();
    }
}

// Cria (Id nulo) ou edita um contato. ConsentimentoWhatsApp=true registra data/autor na primeira vez;
// false apaga o registro (o contato deixa de receber por WhatsApp).
public record SalvarContatoObraCommand(
    Guid ObraId,
    Guid? Id,
    PapelContatoObra Papel,
    string Nome,
    string? Cargo,
    string? WhatsApp,
    string? Email,
    bool RecebeOcorrencias,
    bool RecebeRelatorios,
    bool RecebeDds,
    bool RecebeInspecoes,
    CanalPreferidoContato CanalPreferido,
    string? SubstitutoNome,
    string? SubstitutoWhatsApp,
    string? SubstitutoEmail,
    bool ConsentimentoWhatsApp,
    string? RegistradoPor = null) : IRequest<ContatoObraDto>;

public class SalvarContatoObraCommandValidator : AbstractValidator<SalvarContatoObraCommand>
{
    public SalvarContatoObraCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty();
        RuleFor(x => x.Papel).IsInEnum().WithMessage("Papel inválido.");
        RuleFor(x => x.CanalPreferido).IsInEnum().WithMessage("Canal preferido inválido.");
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(150);
        RuleFor(x => x.Cargo).MaximumLength(100);
        RuleFor(x => x.Email).EmailAddress().WithMessage("E-mail inválido.").MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.WhatsApp).Must(TelefoneWhatsApp.EhValido)
            .WithMessage("WhatsApp inválido: informe DDD + número de celular, ex.: (11) 98765-4321.")
            .When(x => !string.IsNullOrWhiteSpace(x.WhatsApp));
        RuleFor(x => x.SubstitutoEmail).EmailAddress().WithMessage("E-mail do substituto inválido.").MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.SubstitutoEmail));
        RuleFor(x => x.SubstitutoWhatsApp).Must(TelefoneWhatsApp.EhValido)
            .WithMessage("WhatsApp do substituto inválido: informe DDD + número.")
            .When(x => !string.IsNullOrWhiteSpace(x.SubstitutoWhatsApp));
        RuleFor(x => x.SubstitutoNome).MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().WithMessage("Canal preferido inclui e-mail: informe o e-mail.")
            .When(x => x.CanalPreferido is CanalPreferidoContato.Email or CanalPreferidoContato.Ambos);
        RuleFor(x => x.WhatsApp).NotEmpty().WithMessage("Canal preferido inclui WhatsApp: informe o número.")
            .When(x => x.CanalPreferido is CanalPreferidoContato.WhatsApp or CanalPreferidoContato.Ambos);
    }
}

public class SalvarContatoObraCommandHandler : IRequestHandler<SalvarContatoObraCommand, ContatoObraDto>
{
    private readonly IAppDbContext _db;

    public SalvarContatoObraCommandHandler(IAppDbContext db) => _db = db;

    public async Task<ContatoObraDto> Handle(SalvarContatoObraCommand request, CancellationToken ct)
    {
        if (!await _db.Obras.AnyAsync(o => o.Id == request.ObraId, ct))
            throw new KeyNotFoundException($"Obra {request.ObraId} não encontrada.");

        ContatoObra contato;
        if (request.Id is { } id)
        {
            contato = await _db.ContatosObra.FirstOrDefaultAsync(c => c.Id == id && c.ObraId == request.ObraId, ct)
                ?? throw new KeyNotFoundException($"Contato {id} não encontrado.");
        }
        else
        {
            contato = new ContatoObra { ObraId = request.ObraId };
        }

        var ocupado = await _db.ContatosObra.AnyAsync(c =>
            c.ObraId == request.ObraId && c.Papel == request.Papel && c.Id != contato.Id, ct);
        if (ocupado)
            throw new InvalidOperationException("Esta obra já tem um contato ativo neste papel. Edite ou remova o atual.");

        contato.Papel = request.Papel;
        contato.Nome = request.Nome.Trim();
        contato.Cargo = Limpar(request.Cargo);
        contato.WhatsApp = TelefoneWhatsApp.Normalizar(request.WhatsApp);
        contato.Email = Limpar(request.Email)?.ToLowerInvariant();
        contato.RecebeOcorrencias = request.RecebeOcorrencias;
        contato.RecebeRelatorios = request.RecebeRelatorios;
        contato.RecebeDds = request.RecebeDds;
        contato.RecebeInspecoes = request.RecebeInspecoes;
        contato.CanalPreferido = request.CanalPreferido;
        contato.SubstitutoNome = Limpar(request.SubstitutoNome);
        contato.SubstitutoWhatsApp = TelefoneWhatsApp.Normalizar(request.SubstitutoWhatsApp);
        contato.SubstitutoEmail = Limpar(request.SubstitutoEmail)?.ToLowerInvariant();

        if (request.ConsentimentoWhatsApp && contato.WhatsApp is not null)
        {
            if (contato.ConsentimentoWhatsAppEm is null)
            {
                contato.ConsentimentoWhatsAppEm = DateTime.UtcNow;
                contato.ConsentimentoWhatsAppRegistradoPor = Limpar(request.RegistradoPor) ?? "Equipe de SST";
            }
        }
        else
        {
            contato.ConsentimentoWhatsAppEm = null;
            contato.ConsentimentoWhatsAppRegistradoPor = null;
        }

        if (request.Id is null) _db.ContatosObra.Add(contato);
        await _db.SaveChangesAsync(ct);
        return ContatoObraMapeamento.ParaDto(contato);
    }

    private static string? Limpar(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

public record RemoverContatoObraCommand(Guid ObraId, Guid ContatoId) : IRequest;

public class RemoverContatoObraCommandHandler : IRequestHandler<RemoverContatoObraCommand>
{
    private readonly IAppDbContext _db;

    public RemoverContatoObraCommandHandler(IAppDbContext db) => _db = db;

    public async Task Handle(RemoverContatoObraCommand request, CancellationToken ct)
    {
        var contato = await _db.ContatosObra.FirstOrDefaultAsync(c => c.Id == request.ContatoId && c.ObraId == request.ObraId, ct)
            ?? throw new KeyNotFoundException($"Contato {request.ContatoId} não encontrado.");
        contato.Ativo = false;
        await _db.SaveChangesAsync(ct);
    }
}
