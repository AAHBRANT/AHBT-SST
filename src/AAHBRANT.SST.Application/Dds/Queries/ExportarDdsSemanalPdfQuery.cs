using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Dds.Queries;

public record ExportarDdsSemanalPdfQuery(Guid Id) : IRequest<byte[]?>;

public class ExportarDdsSemanalPdfQueryHandler : IRequestHandler<ExportarDdsSemanalPdfQuery, byte[]?>
{
    private readonly IMediator _mediator;
    private readonly IAppDbContext _db;
    private readonly IDdsSemanalPdfService _pdf;
    private readonly IRegistradorRastreabilidadeService _rastreabilidade;

    public ExportarDdsSemanalPdfQueryHandler(IMediator mediator, IAppDbContext db, IDdsSemanalPdfService pdf, IRegistradorRastreabilidadeService rastreabilidade)
    {
        _mediator = mediator;
        _db = db;
        _pdf = pdf;
        _rastreabilidade = rastreabilidade;
    }

    public async Task<byte[]?> Handle(ExportarDdsSemanalPdfQuery request, CancellationToken ct)
    {
        var detalhe = await _mediator.Send(new ObterDdsSemanalDetalheQuery(request.Id), ct);
        if (detalhe is null) return null;

        var logoConteudo = await _db.Obras
            .Where(o => o.Id == detalhe.Semanal.ObraId)
            .Select(o => o.LogoConteudo)
            .FirstOrDefaultAsync(ct);

        var dias = detalhe.Dias
            .Select(d => d.ObraParalisada
                // Obra paralisada no dia (20/12/2026): reusa a linha de dia sem atividade com o texto próprio.
                ? new DdsSemanalPdfDiaModelo(d.DiaSemana, d.Data, d.AtividadesNomes, d.TemaLivreNome, true, null, $"Obra paralisada — {d.MotivoParalisacao}")
                : new DdsSemanalPdfDiaModelo(d.DiaSemana, d.Data, d.AtividadesNomes, d.TemaLivreNome, d.SemExpediente, d.MotivoSemExpediente))
            .ToList();

        // Presença: união de todos os trabalhadores que participaram de QUALQUER dia da semana,
        // com uma coluna booleana por dia (mesma grade Seg-Sex do papel) — não é o mesmo trabalhador
        // repetido por dia, é uma linha só com 5 marcações.
        var diasComRegistro = detalhe.Dias.Where(d => d.DdsId.HasValue).ToList();
        var ddsIds = diasComRegistro.Select(d => d.DdsId!.Value).ToList();

        var participantes = await _db.DdsParticipantes
            .Where(p => ddsIds.Contains(p.DdsId) && p.Ativo)
            .Include(p => p.Trabalhador).ThenInclude(t => t!.Funcao)
            .ToListAsync(ct);

        var presencas = participantes
            .GroupBy(p => p.TrabalhadorId)
            .Select(g =>
            {
                var trabalhador = g.First().Trabalhador;
                var diasParticipados = g.Select(p => p.DdsId).ToHashSet();
                var presencaPorDia = diasComRegistro.Select(d => diasParticipados.Contains(d.DdsId!.Value)).ToList();
                return new DdsSemanalPdfLinhaPresenca(
                    trabalhador?.Nome ?? string.Empty,
                    trabalhador?.Funcao?.Nome ?? string.Empty,
                    trabalhador?.Matricula ?? string.Empty,
                    presencaPorDia);
            })
            .OrderBy(p => p.Nome)
            .ToList();

        var rastreio = await _rastreabilidade.GarantirAsync(nameof(Domain.Entidades.DdsSemanal), request.Id, ct);

        var modelo = new DdsSemanalPdfModelo(
            detalhe.Semanal.ObraNome,
            logoConteudo,
            detalhe.Semanal.Tipo switch
            {
                TipoDdsSemanal.Terceirizados => "Empregados Terceirizados",
                TipoDdsSemanal.ProprioseTerceirizados => "Empregados Próprios e Terceirizados",
                _ => "Empregados Próprios",
            },
            detalhe.Semanal.EmpresaTerceirizada,
            detalhe.Semanal.NumeroDocumento,
            detalhe.Semanal.LocalFrenteServico,
            detalhe.Semanal.ResponsavelUsuarioNome,
            detalhe.Semanal.DataInicioSemana,
            detalhe.Semanal.DataFimSemana,
            dias,
            presencas,
            detalhe.Semanal.ResponsavelObraSstNome,
            detalhe.Semanal.ResponsavelEmpresaTerceirizadaNome,
            detalhe.Semanal.ResponsavelEmpresaTerceirizadaFuncao,
            detalhe.AssinaturaResponsavelDds,
            detalhe.AssinaturaResponsavelObraSst,
            rastreio.ConteudoHash,
            rastreio.UrlValidacaoPublica,
            rastreio.QrCodePng,
            rastreio.TemAssinatura);

        var pdf = _pdf.Gerar(modelo);
        // Guarda a cópia exata emitida e o SHA-256 dela — é o que permite conferir, depois,
        // que o arquivo em mãos não foi adulterado (ver HashArquivoCalculador).
        await _rastreabilidade.RegistrarArquivoAsync(rastreio.DocumentoId, pdf, ct);
        return pdf;
    }
}
