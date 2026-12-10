using AAHBRANT.SST.Application.Acidentes.RelatoIa;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.AcoesPlano.Commands;

public record CriarAcaoPlanoCommand(
    string OrigemTipo,
    Guid OrigemId,
    TipoAcaoPlano Tipo,
    string Descricao,
    Guid? ResponsavelUsuarioId,
    PrioridadeAcao Prioridade,
    DateTime? Prazo,
    // "Como se resolve": obrigatório nas ações de ocorrência (não há mais conclusão manual).
    TipoResolucaoAcaoPlano? TipoResolucao = null,
    Guid? ResolucaoCursoTreinamentoId = null,
    TipoInspecao? ResolucaoTipoInspecao = null,
    Guid? ResolucaoCatalogoEpiId = null,
    Guid? ResolucaoTemaInspecaoId = null) : IRequest<Guid>;

public class CriarAcaoPlanoCommandValidator : AbstractValidator<CriarAcaoPlanoCommand>
{
    public CriarAcaoPlanoCommandValidator()
    {
        RuleFor(x => x.OrigemTipo).NotEmpty().MaximumLength(100);
        RuleFor(x => x.OrigemId).NotEmpty();
        RuleFor(x => x.Descricao).NotEmpty().MaximumLength(500);
    }
}

public class CriarAcaoPlanoCommandHandler : IRequestHandler<CriarAcaoPlanoCommand, Guid>
{
    private readonly IAppDbContext _db;

    public CriarAcaoPlanoCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Guid> Handle(CriarAcaoPlanoCommand request, CancellationToken ct)
    {
        await _db.GarantirOrigemAcaoPlanoNoEscopoAsync(request.OrigemTipo, request.OrigemId, ct);

        // Procedimento de Inspeção Técnica de Campo (§7): quando o prazo não é informado
        // explicitamente, sugere um valor a partir da prioridade (Crítica=24h/Alta=48h/Média=5 dias
        // úteis/Baixa=10 dias úteis) — ver SlaPrioridadeCalculator. O usuário pode ajustar depois via
        // AtualizarAcaoPlanoCommand; os prazos do documento são "referência para parametrização",
        // não um teto rígido.
        var prazo = request.Prazo ?? SlaPrioridadeCalculator.CalcularPrazoSugerido(request.Prioridade, DateTime.UtcNow);

        var acao = new AcaoPlano
        {
            OrigemTipo = request.OrigemTipo,
            OrigemId = request.OrigemId,
            Tipo = request.Tipo,
            Descricao = request.Descricao,
            ResponsavelUsuarioId = request.ResponsavelUsuarioId,
            Prioridade = request.Prioridade,
            Prazo = prazo,
        };

        // Plano de ocorrência: toda ação tem responsável designado e se resolve por um fato do sistema
        // (treinamento, inspeção ou entrega de EPI). Quem concluía "à mão" validou um plano inteiro por engano.
        if (request.OrigemTipo == nameof(Acidente) && request.ResponsavelUsuarioId is null)
            throw new InvalidOperationException("Designe quem vai resolver esta ação.");
        if (request.TipoResolucao is not null || request.OrigemTipo == nameof(Acidente))
            await VinculoResolucaoAcaoPlano.AplicarAsync(_db, acao, request.TipoResolucao, request.ResolucaoCursoTreinamentoId,
                request.ResolucaoTipoInspecao, request.ResolucaoCatalogoEpiId, ct, request.ResolucaoTemaInspecaoId);

        _db.AcoesPlano.Add(acao);
        if (acao.OrigemTipo == nameof(Acidente) && acao.TipoResolucao == TipoResolucaoAcaoPlano.Dds)
            await AgendarDdsAsync(acao, request.Prazo is null, ct);
        await _db.SaveChangesAsync(ct);

        // Fato já aconteceu (ex.: turma do curso já concluída depois da ocorrência): conclui na hora.
        if (acao.TipoResolucao is not null && acao.OrigemTipo == nameof(Acidente))
            await ResolucaoVinculadaAcaoPlano.ConcluirAtendidasAsync(_db, new[] { acao.OrigemId }, ct);
        return acao.Id;
    }

    // Ação de ocorrência comprovada por DDS (09/12/2026): o tema vai para o DDS do dia seguinte da obra,
    // ligado à ação (mesmo agendamento do registro por relato, CriarAcidenteCommand.AgendarTemaDds). Quando
    // o DDS daquele dia é encerrado com o tema, EncerrarDdsCommand conclui a ação.
    private async Task AgendarDdsAsync(AcaoPlano acao, bool usarDiaComoPrazo, CancellationToken ct)
    {
        var acidente = await _db.Acidentes.Where(a => a.Id == acao.OrigemId)
            .Select(a => new { a.ObraId, a.Data, a.Local }).FirstOrDefaultAsync(ct);
        if (acidente is null) return;
        var dia = CalendarioObra.AgoraEmBrasilia().Date.AddDays(1);
        if (usarDiaComoPrazo) acao.Prazo = dia;

        var nome = acao.Descricao.Trim();
        if (nome.Length > 200) nome = nome[..200];
        var catalogo = await _db.CatalogosTemaDds.FirstOrDefaultAsync(c => c.Nome == nome, ct);
        if (catalogo is null)
        {
            catalogo = new CatalogoTemaDds { Nome = nome, Descricao = acao.Descricao.Trim() };
            _db.CatalogosTemaDds.Add(catalogo);
        }
        _db.TemasDdsAgendados.Add(new TemaDdsAgendado
        {
            ObraId = acidente.ObraId,
            Data = dia,
            CatalogoTemaDdsId = catalogo.Id,
            OrigemTipo = nameof(Acidente),
            OrigemId = acao.OrigemId,
            DescricaoOrigem = $"ocorrência de {acidente.Data:dd/MM} · {acidente.Local}",
            AcaoPlanoId = acao.Id,
        });
    }
}
