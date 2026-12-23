using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Inspecoes.Queries;

// Publico = versão aberta pelo QR sem login: com as fotos, sem assinatura nem link de validação (que mostra quem
// assinou), decisão do usuário em 23/12/2026. Só lê: não finaliza, não registra e não troca o arquivo oficial.
public record ExportarInspecaoPdfQuery(Guid Id, bool Publico = false) : IRequest<byte[]?>;

public class ExportarInspecaoPdfQueryHandler : IRequestHandler<ExportarInspecaoPdfQuery, byte[]?>
{
    private readonly IMediator _mediator;
    private readonly IAppDbContext _db;
    private readonly IInspecaoPdfService _pdf;
    private readonly IRegistradorRastreabilidadeService _rastreabilidade;
    private readonly ILogger<ExportarInspecaoPdfQueryHandler> _logger;
    private readonly IImagemBiometricaCriptografia? _cripto;
    private readonly IQrCodeDocumentoService? _qrCode;

    public ExportarInspecaoPdfQueryHandler(IMediator mediator, IAppDbContext db, IInspecaoPdfService pdf, IRegistradorRastreabilidadeService rastreabilidade,
        ILogger<ExportarInspecaoPdfQueryHandler> logger, IImagemBiometricaCriptografia? cripto = null, IQrCodeDocumentoService? qrCode = null)
    {
        _logger = logger;
        _mediator = mediator;
        _db = db;
        _pdf = pdf;
        _rastreabilidade = rastreabilidade;
        _cripto = cripto;
        _qrCode = qrCode;
    }

    public async Task<byte[]?> Handle(ExportarInspecaoPdfQuery request, CancellationToken ct)
    {
        var detalhe = await _mediator.Send(new ObterInspecaoDetalheQuery(request.Id), ct);
        if (detalhe is null) return null;

        // Inspeção assinada cujo documento não fechou (finalização falhava até 30/10): fecha agora, para o PDF
        // sair com o selo e a validação. A própria finalização chama esta query de novo com o documento já
        // finalizado, então não entra em laço.
        if (!request.Publico)
            await FinalizacaoAutomaticaDocumento.TentarAsync(_db, _mediator, _logger, nameof(Inspecao), request.Id, ct);

        // O DTO de detalhe só carrega TemFoto/TemFotoDepois (booleans) — os bytes das fotos são
        // buscados à parte aqui, só para o PDF, mesmo raciocínio de ExportarFichaEpiTrabalhadorQuery.
        var fotosPorResposta = await _db.InspecaoItemRespostas
            .Where(r => r.InspecaoId == request.Id)
            .Select(r => new { r.Id, r.FotoConteudo, r.FotoDepoisConteudo })
            .ToDictionaryAsync(r => r.Id, ct);
        var idsRespostas = fotosPorResposta.Keys.ToList();
        var fotoAdicionalPorResposta = await _db.InspecaoItemFotosAdicionais
            .Where(f => idsRespostas.Contains(f.InspecaoItemRespostaId) && f.Ordem == 2)
            .Select(f => new { f.InspecaoItemRespostaId, f.FotoConteudo })
            .ToDictionaryAsync(f => f.InspecaoItemRespostaId, f => f.FotoConteudo, ct);

        var obraLogoConteudo = await _db.Obras
            .Where(o => o.Id == detalhe.Inspecao.ObraId)
            .Select(o => o.LogoConteudo)
            .FirstOrDefaultAsync(ct);

        var itens = detalhe.Respostas.Select(r =>
        {
            fotosPorResposta.TryGetValue(r.Id, out var fotos);
            return new InspecaoPdfItemModelo(
                r.Ordem,
                r.Descricao,
                r.Secao,
                r.Local,
                r.StatusItem,
                r.Observacao,
                r.PlanoDeAcao,
                r.ResponsavelUsuarioNome,
                r.Prazo,
                fotos?.FotoConteudo is { Length: > 0 } antes ? antes : null,
                fotos?.FotoDepoisConteudo is { Length: > 0 } depois ? depois : null,
                fotoAdicionalPorResposta.GetValueOrDefault(r.Id) is { Length: > 0 } adicional ? adicional : null);
        }).ToList();

        var inspecao = await _db.Inspecoes.FirstAsync(i => i.Id == request.Id, ct);
        var rastreio = request.Publico ? null : await _rastreabilidade.GarantirAsync(nameof(Inspecao), request.Id, ct);
        var assinatura = request.Publico ? null : await ObterAssinaturaFinalizada(request.Id, ct);

        List<string>? identificacaoVeiculo = null;
        if (detalhe.Inspecao.VeiculoId is not null)
        {
            var i = detalhe.Inspecao;
            identificacaoVeiculo = new List<string>
            {
                $"Tipo: {DescreverTipoVeiculo(i.VeiculoTipo)}",
                $"Placa/Prefixo: {i.VeiculoPlacaPrefixo}",
            };
            if (!string.IsNullOrWhiteSpace(i.VeiculoMarcaModelo)) identificacaoVeiculo.Add($"Marca/Modelo: {i.VeiculoMarcaModelo}");
            if (!string.IsNullOrWhiteSpace(i.VeiculoEmpresa)) identificacaoVeiculo.Add($"Subcontratada: {i.VeiculoEmpresa}");
        }
        else if (detalhe.Inspecao.ItemInspecionavelId is not null)
        {
            // Item de tema criado pelo usuário (ex.: um andaime): mesma linha de identificação dos veículos.
            var i = detalhe.Inspecao;
            identificacaoVeiculo = new List<string>
            {
                $"Tema: {i.TemaInspecaoNome ?? "—"}",
                $"Item: {i.ItemInspecionavelIdentificacao ?? "—"}",
            };
        }

        var tipoDescricao = DescreverTipoInspecao(detalhe.Inspecao.TipoInspecao);
        var docAssinatura = request.Publico ? null : await _db.DocumentosAssinatura.AsNoTracking()
            .Include(d => d.Signatarios)
            .Where(d => d.EntidadeTipo == nameof(Inspecao) && d.EntidadeId == request.Id && d.Status != StatusDocumentoAssinatura.Cancelado)
            .OrderByDescending(d => d.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);
        var assinaturasAtivas = docAssinatura?.Signatarios.Where(s => s.Ativo).ToList() ?? new List<DocumentoSignatario>();
        var dadosSignatarios = assinaturasAtivas.Count > 0
            ? await MontadorCertificadoAssinaturas.CarregarSignatariosAsync(_db, assinaturasAtivas.Select(s => s.TrabalhadorId), ct)
            : new Dictionary<Guid, MontadorCertificadoAssinaturas.DadosSignatario>();
        var painel = new PainelCertificado("Inspeção", $"Inspeção — {tipoDescricao} · {detalhe.Inspecao.Data:dd/MM/yyyy}", new List<SecaoPainelCertificado>
        {
            new("Inspeção", new List<LinhaPainelCertificado>
            {
                new("Checklist", $"{detalhe.Inspecao.ChecklistModeloNome} (v{detalhe.Inspecao.ChecklistModeloVersao})"),
                new("Data", detalhe.Inspecao.Data.ToString("dd/MM/yyyy")),
                new("Nº", inspecao.NumeroDocumento ?? "—"),
                new("Responsável", detalhe.Inspecao.ResponsavelUsuarioNome),
            }),
        });
        var certificado = docAssinatura is null || rastreio is null || assinaturasAtivas.Count == 0
            ? null
            : await MontadorCertificadoAssinaturas.MontarAsync(
                _db, _cripto, _qrCode, docAssinatura, assinaturasAtivas, dadosSignatarios,
                _ => $"Inspeção — {tipoDescricao}",
                $"Inspeção — {tipoDescricao}",
                $"Inspeção — {tipoDescricao} · {detalhe.Inspecao.Data:dd/MM/yyyy} · {detalhe.Inspecao.ObraNome}",
                detalhe.Inspecao.ObraNome ?? string.Empty, obraLogoConteudo, rastreio, painel, compacto: false, ct);

        var modelo = new InspecaoPdfModelo(
            detalhe.Inspecao.ObraNome,
            obraLogoConteudo,
            tipoDescricao,
            detalhe.Inspecao.ChecklistModeloNome,
            detalhe.Inspecao.ChecklistModeloVersao,
            detalhe.Inspecao.Data,
            detalhe.Inspecao.ResponsavelUsuarioNome,
            detalhe.Inspecao.Status switch
            {
                StatusInspecao.Concluida => "Concluída",
                StatusInspecao.AguardandoAssinatura => "Aguardando assinatura",
                _ => "Em andamento",
            },
            itens,
            inspecao.NumeroDocumento,
            assinatura?.ConteudoHash ?? rastreio?.ConteudoHash ?? string.Empty,
            assinatura?.UrlValidacaoPublica ?? rastreio?.UrlValidacaoPublica ?? string.Empty,
            assinatura?.QrCodePng ?? rastreio?.QrCodePng ?? Array.Empty<byte>(),
            assinatura is not null || rastreio is { TemAssinatura: true },
            assinatura,
            identificacaoVeiculo,
            detalhe.Inspecao.TipoInspecao is TipoInspecao.Veiculo or TipoInspecao.Tema,
            certificado,
            request.Publico);

        var pdf = _pdf.Gerar(modelo);
        // Guarda a cópia exata emitida e o SHA-256 dela — é o que permite conferir, depois,
        // que o arquivo em mãos não foi adulterado (ver HashArquivoCalculador).
        if (rastreio is not null)
            await _rastreabilidade.RegistrarArquivoAsync(rastreio.DocumentoId, pdf, ct);
        return pdf;
    }

    private async Task<InspecaoPdfAssinaturaModelo?> ObterAssinaturaFinalizada(Guid inspecaoId, CancellationToken ct)
    {
        var documento = await _db.DocumentosAssinatura
            .Where(d => d.EntidadeTipo == nameof(Inspecao)
                && d.EntidadeId == inspecaoId
                && d.Status == StatusDocumentoAssinatura.Finalizado
                && d.FinalizadoEm != null
                && d.ConteudoHash != null
                && d.TokenValidacaoPublica != null)
            .OrderByDescending(d => d.FinalizadoEm)
            .Select(d => new
            {
                d.Id,
                d.FinalizadoEm,
                d.ConteudoHash,
                d.TokenValidacaoPublica,
            })
            .FirstOrDefaultAsync(ct);

        if (documento is null)
            return null;

        var signatarios = await _db.DocumentoSignatarios
            .Where(s => s.DocumentoAssinaturaId == documento.Id)
            .OrderBy(s => s.AssinadoEm)
            .Join(_db.Trabalhadores, s => s.TrabalhadorId, t => t.Id,
                (s, t) => new InspecaoPdfSignatarioModelo(
                    t.Nome,
                    DescreverMetodoAssinatura(s.MetodoAutenticacao),
                    s.AssinadoEm,
                    t.Funcao != null ? t.Funcao.Nome : null,
                    s.MetodoAutenticacao))
            .ToListAsync(ct);

        var finalizadoEm = documento.FinalizadoEm!.Value;
        var qrCode = await _rastreabilidade.GarantirAsync(nameof(Inspecao), inspecaoId, ct);
        return new InspecaoPdfAssinaturaModelo(
            finalizadoEm,
            documento.ConteudoHash!,
            qrCode.UrlValidacaoPublica,
            qrCode.QrCodePng,
            signatarios);
    }

    private static string DescreverTipoInspecao(TipoInspecao tipo) => tipo switch
    {
        TipoInspecao.Obra => "Obra",
        TipoInspecao.Canteiro => "Canteiro de obras",
        TipoInspecao.Epi => "EPI",
        TipoInspecao.Epc => "EPC",
        TipoInspecao.Maquinas => "Máquinas",
        TipoInspecao.Ferramentas => "Ferramentas",
        TipoInspecao.Andaimes => "Andaimes",
        TipoInspecao.Escadas => "Escadas",
        TipoInspecao.Eletrica => "Instalações elétricas",
        TipoInspecao.Altura => "Trabalho em altura",
        TipoInspecao.EspacoConfinado => "Espaço confinado",
        TipoInspecao.Comportamental => "Comportamental",
        TipoInspecao.Terceiros => "Terceiros",
        TipoInspecao.Alojamento => "Alojamento",
        TipoInspecao.Veiculo => "Veículo",
        TipoInspecao.Tema => "Tema",
        _ => tipo.ToString(),
    };

    private static string DescreverTipoVeiculo(TipoVeiculo? tipo) => tipo switch
    {
        TipoVeiculo.CaminhaoBasculante => "Caminhão basculante",
        TipoVeiculo.Retroescavadeira => "Retroescavadeira",
        TipoVeiculo.EscavadeiraHidraulica => "Escavadeira hidráulica",
        TipoVeiculo.CaminhaoCarroceria => "Caminhão carroceria",
        TipoVeiculo.CaminhaoMunck => "Caminhão munck",
        _ => "Veículo",
    };

    private static string DescreverMetodoAssinatura(MetodoAutenticacaoAssinatura metodo) => metodo switch
    {
        MetodoAutenticacaoAssinatura.Biometria => "Digital (leitor Futronic FS80H)",
        MetodoAutenticacaoAssinatura.SessaoLogada => "Sessão logada",
        MetodoAutenticacaoAssinatura.ReconhecimentoFacial => "Reconhecimento facial",
        _ => metodo.ToString(),
    };
}
