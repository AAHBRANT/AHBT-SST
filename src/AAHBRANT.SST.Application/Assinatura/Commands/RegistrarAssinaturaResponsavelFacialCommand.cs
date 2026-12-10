using AAHBRANT.SST.Application.Assinatura.Queries;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Assinatura.Commands;

// Fim da assinatura por login (10/12/2026): o técnico ou engenheiro de segurança assina por reconhecimento facial
// os documentos em que antes usava o login — entrega/devolução de EPI e entrega de uniforme (papel ResponsavelSst),
// DDS semanal (papel do campo escolhido), inspeção e ocorrência (papel decidido pelas regras do motor).
// O rosto é procurado no grupo facial da obra do documento; se não estiver lá (técnico de outra obra), nos grupos
// das obras onde há Técnico/Engenheiro de Segurança cadastrado.
public record RegistrarAssinaturaResponsavelFacialCommand(
    Guid DocumentoAssinaturaId,
    byte[] FotoJpeg,
    string? FotoContentType = null,
    PapelAssinatura? PapelDdsSemanal = null,
    string? IpAddress = null,
    LocalizacaoAssinatura? Localizacao = null,
    DateTime? CapturadaEm = null) : IRequest<DocumentoSignatarioDto>;

public class RegistrarAssinaturaResponsavelFacialCommandValidator : AbstractValidator<RegistrarAssinaturaResponsavelFacialCommand>
{
    public RegistrarAssinaturaResponsavelFacialCommandValidator()
    {
        RuleFor(x => x.DocumentoAssinaturaId).NotEmpty();
        RuleFor(x => x.FotoJpeg).NotEmpty();
        RuleFor(x => x.PapelDdsSemanal)
            .Must(p => p is null or PapelAssinatura.ResponsavelDds or PapelAssinatura.ResponsavelObraSst)
            .WithMessage("Campo de assinatura do DDS semanal inválido.");
    }
}

public class RegistrarAssinaturaResponsavelFacialCommandHandler : IRequestHandler<RegistrarAssinaturaResponsavelFacialCommand, DocumentoSignatarioDto>
{
    public static readonly HashSet<string> TiposAceitos = new(StringComparer.Ordinal)
    {
        "EntregaEpi", "DevolucaoEpi", "EntregaUniforme", "DdsSemanal", "Inspecao", "Acidente", "Treinamento",
    };

    private readonly IAppDbContext _db;
    private readonly IAutenticacaoFacialService _facial;
    private readonly IRegistradorAssinaturaService _registrador;

    public RegistrarAssinaturaResponsavelFacialCommandHandler(IAppDbContext db, IAutenticacaoFacialService facial, IRegistradorAssinaturaService registrador)
    {
        _db = db;
        _facial = facial;
        _registrador = registrador;
    }

    public async Task<DocumentoSignatarioDto> Handle(RegistrarAssinaturaResponsavelFacialCommand request, CancellationToken ct)
    {
        var documento = await _db.DocumentosAssinatura.FirstOrDefaultAsync(d => d.Id == request.DocumentoAssinaturaId, ct);
        if (documento is null || !TiposAceitos.Contains(documento.EntidadeTipo)
            || !await EscopoDocumentoAssinatura.PodeVerAsync(_db, documento.EntidadeTipo, documento.EntidadeId, ct))
            throw new KeyNotFoundException("Documento de assinatura não encontrado.");

        PapelAssinatura? papel = documento.EntidadeTipo switch
        {
            "EntregaEpi" or "DevolucaoEpi" or "EntregaUniforme" => PapelAssinatura.ResponsavelSst,
            "DdsSemanal" => request.PapelDdsSemanal
                ?? throw new InvalidOperationException("Escolha o campo do DDS semanal que você vai assinar."),
            // Certificado avulso: quem assina no lugar do antigo login é o instrutor (precisa de perfil de instrutor).
            "Treinamento" => PapelAssinatura.Instrutor,
            _ => null,
        };

        var obraDoDocumento = await ObraDoDocumentoAsync(documento.EntidadeTipo, documento.EntidadeId, ct);
        var identificacao = await IdentificarAsync(obraDoDocumento, request.FotoJpeg, ct);

        return await _registrador.RegistrarAsync(
            documento.Id, identificacao with { CapturadaEmDeclarada = request.CapturadaEm },
            request.IpAddress, ct, request.FotoJpeg, request.FotoContentType, papel: papel, localizacao: request.Localizacao);
    }

    private async Task<ResultadoAutenticacaoAssinatura> IdentificarAsync(Guid? obraDoDocumento, byte[] foto, CancellationToken ct)
    {
        var obras = new List<Guid>();
        if (obraDoDocumento is { } o) obras.Add(o);
        // Técnico/engenheiro de outra obra: o rosto dele está no grupo da obra DELE.
        var funcoes = await _db.Trabalhadores.IgnoreQueryFilters()
            .Where(t => t.Ativo && t.Funcao != null)
            .Select(t => new { t.ObraId, Funcao = t.Funcao!.Nome })
            .ToListAsync(ct);
        obras.AddRange(funcoes
            .Where(t => FuncaoSstClassifier.EhTecnicoSeguranca(t.Funcao) || FuncaoSstClassifier.EhEngenheiroSeguranca(t.Funcao))
            .Select(t => t.ObraId).Distinct().Where(id => !obras.Contains(id)));
        // Instrutores (certificado): o rosto está no grupo da obra do instrutor.
        var obrasInstrutores = await _db.PerfisInstrutor.IgnoreQueryFilters()
            .Join(_db.Trabalhadores.IgnoreQueryFilters(), p => p.TrabalhadorId, t => t.Id, (p, t) => t.ObraId)
            .Distinct().ToListAsync(ct);
        obras.AddRange(obrasInstrutores.Where(id => !obras.Contains(id)));

        ResultadoIdentificacaoFacial? ultima = null;
        foreach (var obra in obras)
        {
            ultima = await _facial.IdentificarAsync(obra, foto, ct);
            if (ultima.Aceito) return ultima.Resultado!;
            // Problema da foto (sem rosto, dois rostos): não adianta tentar outras obras.
            if (ultima.Motivo is MotivoRejeicaoFacial.NenhumRostoDetectado or MotivoRejeicaoFacial.MultiplosRostosDetectados) break;
        }
        var motivo = ultima?.Motivo ?? MotivoRejeicaoFacial.RostoNaoReconhecido;
        throw new RejeicaoFacialException(motivo, MensagemRejeicaoFacial.Para(motivo));
    }

    private async Task<Guid?> ObraDoDocumentoAsync(string tipo, Guid id, CancellationToken ct) => tipo switch
    {
        "EntregaEpi" or "DevolucaoEpi" => await _db.EntregasEpi.IgnoreQueryFilters().Where(e => e.Id == id)
            .Select(e => (Guid?)e.Trabalhador!.ObraId).FirstOrDefaultAsync(ct),
        "EntregaUniforme" => await _db.EntregasUniforme.IgnoreQueryFilters().Where(e => e.Id == id)
            .Select(e => (Guid?)e.Trabalhador!.ObraId).FirstOrDefaultAsync(ct),
        "DdsSemanal" => await _db.DdsSemanais.IgnoreQueryFilters().Where(d => d.Id == id).Select(d => (Guid?)d.ObraId).FirstOrDefaultAsync(ct),
        "Inspecao" => await _db.Inspecoes.IgnoreQueryFilters().Where(i => i.Id == id).Select(i => (Guid?)i.ObraId).FirstOrDefaultAsync(ct),
        "Treinamento" => await _db.Treinamentos.IgnoreQueryFilters().Where(t => t.Id == id)
            .Select(t => (Guid?)t.Trabalhador!.ObraId).FirstOrDefaultAsync(ct),
        "Acidente" => await _db.Acidentes.IgnoreQueryFilters().Where(a => a.Id == id).Select(a => (Guid?)a.ObraId).FirstOrDefaultAsync(ct),
        _ => null,
    };
}
