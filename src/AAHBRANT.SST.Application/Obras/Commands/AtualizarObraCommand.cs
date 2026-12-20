using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Obras.Commands;

public record AtualizarObraCommand(
    Guid Id,
    string Codigo,
    string Nome,
    string? Cliente,
    StatusObra Status,
    DateTime? DataInicio,
    DateTime? DataPrevisaoTermino,
    DateTime? DataTerminoReal,
    string? Endereco,
    string? Cidade,
    string? Uf,
    string? Cnpj = null,
    string? Cep = null,
    string? Cnae = null,
    int? GrauRisco = null,
    string? Cno = null) : IRequest;

public class AtualizarObraCommandValidator : AbstractValidator<AtualizarObraCommand>
{
    public AtualizarObraCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Codigo).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Uf).MaximumLength(2);
        RuleFor(x => x.Cep).MaximumLength(10);
        RuleFor(x => x.Cnpj).MaximumLength(18);
        RuleFor(x => x.Cnae).MaximumLength(200);
        RuleFor(x => x.GrauRisco).InclusiveBetween(1, 4).When(x => x.GrauRisco.HasValue);
        RuleFor(x => x.Cno).MaximumLength(20);
    }
}

public class AtualizarObraCommandHandler : IRequestHandler<AtualizarObraCommand>
{
    private readonly IAppDbContext _db;

    public AtualizarObraCommandHandler(IAppDbContext db) => _db = db;

    public async Task Handle(AtualizarObraCommand request, CancellationToken ct)
    {
        var obra = await _db.Obras.FirstOrDefaultAsync(o => o.Id == request.Id, ct)
            ?? throw new KeyNotFoundException($"Obra {request.Id} não encontrada.");

        obra.Codigo = request.Codigo;
        obra.Nome = request.Nome;
        if (request.Cliente is not null)
            obra.Cliente = string.IsNullOrWhiteSpace(request.Cliente) ? null : request.Cliente.Trim();
        // Paralisação (20/12/2026): o status Paralisada só entra e sai pelos botões Paralisar/Retomar, que
        // registram motivo e período. Paralisada -> Concluída/Encerrada fecha o período aberto.
        if (request.Status != obra.Status)
        {
            if (request.Status == StatusObra.Paralisada)
                throw new InvalidOperationException("Para paralisar a obra, use o botão Paralisar obra: ele registra o motivo e o período.");
            if (obra.Status == StatusObra.Paralisada && request.Status is StatusObra.EmAndamento or StatusObra.Planejada)
                throw new InvalidOperationException("Para retomar, use o botão Retomar obra.");
            if (request.Status is StatusObra.Concluida or StatusObra.Encerrada)
            {
                var hoje = FusoBrasilia.Hoje();
                var abertas = await _db.ParalisacoesObra.Where(p => p.ObraId == obra.Id && p.DataRetorno == null).ToListAsync(ct);
                foreach (var p in abertas)
                {
                    var termino = request.DataTerminoReal?.Date ?? hoje;
                    var retorno = termino > hoje ? hoje : termino;
                    if (retorno <= p.DataInicio.Date)
                    {
                        // Agendada (ou começou no próprio dia): não chegou a contar.
                        p.DataRetorno = p.DataInicio.Date;
                        p.Ativo = false;
                    }
                    else
                    {
                        p.DataRetorno = retorno;
                    }
                    p.RetomadaPorNome = "Obra concluída";
                    p.RetomadaEmUtc = FusoBrasilia.UtcAgora();
                }
            }
        }
        obra.Status = request.Status;
        obra.DataInicio = request.DataInicio;
        obra.DataPrevisaoTermino = request.DataPrevisaoTermino;
        obra.DataTerminoReal = request.DataTerminoReal;
        obra.Endereco = string.IsNullOrWhiteSpace(request.Endereco) ? null : request.Endereco.Trim();
        obra.Cidade = string.IsNullOrWhiteSpace(request.Cidade) ? null : request.Cidade.Trim();
        obra.Uf = string.IsNullOrWhiteSpace(request.Uf) ? null : request.Uf.Trim();
        obra.Cep = string.IsNullOrWhiteSpace(request.Cep) ? null : request.Cep.Trim();
        obra.Cnpj = string.IsNullOrWhiteSpace(request.Cnpj) ? null : request.Cnpj.Trim();
        obra.Cnae = string.IsNullOrWhiteSpace(request.Cnae) ? null : request.Cnae.Trim();
        obra.GrauRisco = request.GrauRisco;
        // Nulo = o chamador não enviou o CNO: mantém o que está salvo. Vazio = limpar.
        if (request.Cno is not null)
            obra.Cno = string.IsNullOrWhiteSpace(request.Cno) ? null : request.Cno.Trim();

        await _db.SaveChangesAsync(ct);
    }
}
