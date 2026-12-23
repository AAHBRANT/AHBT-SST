using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.TagsIdentificacao;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Adesivo;

public record GerarAdesivoInspecaoCommand(Guid Id, FormatoAdesivo Formato, int? Posicao) : IRequest<GerarAdesivoInspecaoResultado>;

// NaoEncontrada => 404 (inclusive inspeção de obra fora do escopo); Motivo preenchido => 409 com a mensagem em pt-BR.
public record GerarAdesivoInspecaoResultado(byte[]? Pdf, string? Motivo, bool NaoEncontrada = false);

public class GerarAdesivoInspecaoCommandHandler : IRequestHandler<GerarAdesivoInspecaoCommand, GerarAdesivoInspecaoResultado>
{
    public const int PosicoesPorFolha = 8;
    public const string MotivoPosicaoInvalida = "Posição inválida: escolha uma posição de 1 a 8 na folha.";

    private readonly IAppDbContext _db;
    private readonly IQrCodePerfilPublicoService _qrCodePerfil;
    private readonly IAdesivoInspecaoPdfService _pdf;

    public GerarAdesivoInspecaoCommandHandler(IAppDbContext db, IQrCodePerfilPublicoService qrCodePerfil, IAdesivoInspecaoPdfService pdf)
    {
        _db = db;
        _qrCodePerfil = qrCodePerfil;
        _pdf = pdf;
    }

    public async Task<GerarAdesivoInspecaoResultado> Handle(GerarAdesivoInspecaoCommand request, CancellationToken ct)
    {
        var inspecao = await ElegibilidadeAdesivoInspecao.CarregarNoEscopoAsync(_db, request.Id, ct);
        if (inspecao is null)
            return new GerarAdesivoInspecaoResultado(null, null, NaoEncontrada: true);

        var motivo = ElegibilidadeAdesivoInspecao.Motivo(inspecao);
        if (motivo is not null)
            return new GerarAdesivoInspecaoResultado(null, motivo);

        var posicao = request.Posicao ?? 1;
        if (request.Formato == FormatoAdesivo.A4 && (posicao < 1 || posicao > PosicoesPorFolha))
            return new GerarAdesivoInspecaoResultado(null, MotivoPosicaoInvalida);

        var dados = await AdesivoInspecaoCarregador.MontarAsync(_db, inspecao, ct);
        if (dados is null)
            return new GerarAdesivoInspecaoResultado(null, ElegibilidadeAdesivoInspecao.MotivoObjetoNaoEncontrado);
        if (dados.Situacao is not { } situacao)
            return new GerarAdesivoInspecaoResultado(null, ElegibilidadeAdesivoInspecao.MotivoNaoConcluida);

        var uid = (await TagQrDoObjeto.GarantirAsync(_db, dados.ObjetoTipo, new[] { dados.ObjetoId }, ct))[dados.ObjetoId];

        var logo = await _db.Obras.IgnoreQueryFilters()
            .Where(o => o.Id == dados.ObraId)
            .Select(o => o.LogoConteudo)
            .FirstOrDefaultAsync(ct);

        var urlQr = _qrCodePerfil.MontarUrl(uid);
        if (!string.IsNullOrWhiteSpace(dados.Protocolo))
            urlQr += "?i=" + Uri.EscapeDataString(dados.Protocolo);

        var pdf = _pdf.Gerar(new AdesivoInspecaoPdfModelo(
            situacao,
            dados.ObjetoIdentificacao,
            dados.ObjetoDescricao,
            dados.Tema,
            dados.ObraNome,
            logo is { Length: > 0 } ? logo : null,
            dados.InspecaoEm,
            dados.ProximaInspecaoEm,
            dados.InspetorNome,
            dados.InspetorFuncao,
            dados.Protocolo ?? "—",
            urlQr,
            request.Formato,
            request.Formato == FormatoAdesivo.A4 ? posicao : 1));

        return new GerarAdesivoInspecaoResultado(pdf, null);
    }
}
