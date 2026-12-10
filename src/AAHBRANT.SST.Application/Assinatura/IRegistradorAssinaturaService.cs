using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AAHBRANT.SST.Application.Assinatura.Queries;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Assinatura;

// Movido de IAutenticacaoAssinaturaService.cs (31/08) quando PIN/crachá-QR e WebAuthn/FIDO2 foram
// removidos do sistema (decisão do usuário: único método de assinatura é o Futronic FS80H) — o
// record continua compartilhado pelas estratégias que restaram (Futronic, sessão logada).
// DispositivoAgenteId alimenta o log de assinaturas: qual leitor identificou a digital.
// ValidacaoModelo/GrupoId/RequisicaoId: rastro da validação feita pelo Azure AI Face (assinatura facial).
public record ResultadoAutenticacaoAssinatura(
    Guid TrabalhadorId, MetodoAutenticacaoAssinatura Metodo, Guid? DispositivoAgenteId = null,
    string? ValidacaoModelo = null, string? ValidacaoGrupoId = null, string? ValidacaoRequisicaoId = null,
    double? Confianca = null, DateTime? CapturadaEmDeclarada = null);

// Geolocalização declarada pelo aparelho no momento da assinatura (log de assinaturas da Ficha de EPI).
public record LocalizacaoAssinatura(StatusLocalizacaoAssinatura Status, double? Latitude = null, double? Longitude = null, double? PrecisaoMetros = null)
{
    // Aceita só coordenadas plausíveis; o resto vira "indisponível" em vez de gravar lixo como se fosse prova.
    public LocalizacaoAssinatura Normalizada()
    {
        if (Status != StatusLocalizacaoAssinatura.Capturada) return this with { Latitude = null, Longitude = null, PrecisaoMetros = null };
        var valida = Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180
            && (PrecisaoMetros is null || PrecisaoMetros >= 0);
        return valida ? this : new LocalizacaoAssinatura(StatusLocalizacaoAssinatura.Indisponivel);
    }
}

// Extraído de RegistrarAssinaturaCommandHandler na etapa 13: gravar o DocumentoSignatario + trilha de
// auditoria é idêntico não importa qual estratégia autenticou o trabalhador, só muda como o
// ResultadoAutenticacaoAssinatura foi obtido — cada estratégia tem sua própria cerimônia, mas o que
// acontece depois de autenticado é sempre o mesmo.
public interface IRegistradorAssinaturaService
{
    Task<DocumentoSignatarioDto> RegistrarAsync(
        Guid documentoAssinaturaId,
        ResultadoAutenticacaoAssinatura resultado,
        string? ipAddress,
        CancellationToken ct,
        byte[]? fotoEvidenciaConteudo = null,
        string? fotoEvidenciaContentType = null,
        PapelAssinatura? papel = null,
        LocalizacaoAssinatura? localizacao = null,
        // Aparelho de onde veio a captura, quando a assinatura é registrada depois (encerramento da turma
        // com a evidência guardada na presença). Nulo = o da requisição em andamento.
        string? userAgent = null);
}

public class RegistradorAssinaturaService : IRegistradorAssinaturaService
{
    private readonly IAppDbContext _db;
    private readonly IAuditoriaService _auditoria;

    private readonly IClienteIpProvider? _clienteIp;
    private readonly IMediator? _mediator;
    private readonly ILogger<RegistradorAssinaturaService> _logger;

    public RegistradorAssinaturaService(IAppDbContext db, IAuditoriaService auditoria, IClienteIpProvider? clienteIp = null,
        IMediator? mediator = null, ILogger<RegistradorAssinaturaService>? logger = null)
    {
        _db = db;
        _auditoria = auditoria;
        _clienteIp = clienteIp;
        _mediator = mediator;
        _logger = logger ?? NullLogger<RegistradorAssinaturaService>.Instance;
    }

    public async Task<DocumentoSignatarioDto> RegistrarAsync(
        Guid documentoAssinaturaId,
        ResultadoAutenticacaoAssinatura resultado,
        string? ipAddress,
        CancellationToken ct,
        byte[]? fotoEvidenciaConteudo = null,
        string? fotoEvidenciaContentType = null,
        PapelAssinatura? papel = null,
        LocalizacaoAssinatura? localizacao = null,
        string? userAgent = null)
    {
        var documento = await _db.DocumentosAssinatura.FirstOrDefaultAsync(d => d.Id == documentoAssinaturaId, ct);
        if (documento is null)
            throw new KeyNotFoundException("Documento de assinatura não encontrado.");
        if (documento.Status != StatusDocumentoAssinatura.EmAndamento)
            throw new InvalidOperationException("Este documento não está mais aceitando assinaturas.");

        // Termo de Recebimento e Compromisso (03/10): é pessoal e não pode ser assinado por clique de
        // quem está logado — isso fabricaria a assinatura do funcionário. E, se ele já assinou em
        // papel, o Motor não pode registrar uma assinatura eletrônica por cima.
        if (documento.EntidadeTipo == TermosCompromissoEpi.TermoCompromissoEpiConsulta.EntidadeTipo)
        {
            if (resultado.Metodo == MetodoAutenticacaoAssinatura.SessaoLogada)
                throw new InvalidOperationException("O termo de recebimento e compromisso só pode ser assinado pelo próprio funcionário, por digital ou reconhecimento facial.");
            if (await _db.TermosCompromissoEpiManual.AnyAsync(t => t.TrabalhadorId == documento.EntidadeId, ct))
                throw new InvalidOperationException("Este funcionário já tem o termo registrado como assinado manualmente (em papel).");
        }

        // Instrutor da turma (papel Instrutor): só quem tem perfil de instrutor ativo pode assinar assim, e ele
        // pode ser de outra obra — o filtro de escopo do Trabalhador esconderia quem não é da obra de quem opera.
        // APR (05/11): todos assinam por biometria no quiosque; o papel sai do cadastro da APR (elaboração,
        // supervisão ou envolvido) e quem não está na APR é recusado.
        if (documento.EntidadeTipo == nameof(Apr) && papel is null && resultado.Metodo != MetodoAutenticacaoAssinatura.SessaoLogada)
            papel = await PapelNaAprAsync(documento.EntidadeId, resultado.TrabalhadorId, ct);

        // OS (16/11): o técnico assina só por biometria. A sessão logada nunca mais registra a assinatura do técnico
        // (OS antigas já assinadas por login continuam válidas: são só lidas, ver AssinaturasOrdemServico). O papel
        // TecnicoSegurancaOs só existe na OS.
        // Fim do login (10/12/2026): fora do PGR, toda assinatura é por facial ou digital.
        if (resultado.Metodo == MetodoAutenticacaoAssinatura.SessaoLogada
            && !AssinaturaDoResponsavel.TiposComLoginPermitido.Contains(documento.EntidadeTipo))
            throw new InvalidOperationException(AssinaturaDoResponsavel.MensagemLoginDesativado);

        // Responsável de SST (técnico/engenheiro) na entrega/devolução de EPI e na entrega de uniforme: só por facial ou
        // digital, só nesses documentos e só com a função de segurança. Não é o dono, então pula a conferência de dono.
        var comoResponsavelSst = papel == PapelAssinatura.ResponsavelSst;
        if (comoResponsavelSst && (!AssinaturaDoResponsavel.TiposComResponsavelSst.Contains(documento.EntidadeTipo)
            || resultado.Metodo is not (MetodoAutenticacaoAssinatura.Biometria or MetodoAutenticacaoAssinatura.ReconhecimentoFacial)))
            throw new InvalidOperationException("A assinatura do responsável de segurança vale só na entrega ou devolução de EPI e na entrega de uniforme, por facial ou digital.");

        var ehOs = documento.EntidadeTipo == OrdemServico.EntidadeTipoAssinatura;
        if (ehOs && resultado.Metodo == MetodoAutenticacaoAssinatura.SessaoLogada)
            throw new InvalidOperationException(TecnicoOrdemServicoRegra.MensagemLoginRecusado);
        var comoTecnicoOs = papel == PapelAssinatura.TecnicoSegurancaOs;
        if (comoTecnicoOs && (!ehOs || resultado.Metodo is not (MetodoAutenticacaoAssinatura.Biometria or MetodoAutenticacaoAssinatura.ReconhecimentoFacial)))
            throw new InvalidOperationException("Este papel de assinatura só vale para o técnico da Ordem de Serviço, por digital ou reconhecimento facial.");

        var comoInstrutor = papel == PapelAssinatura.Instrutor;
        if (comoInstrutor && !await _db.PerfisInstrutor.AnyAsync(p => p.TrabalhadorId == resultado.TrabalhadorId, ct))
            throw new InvalidOperationException("Este trabalhador não tem perfil de instrutor cadastrado.");
        // O instrutor da integração pode ser de outra obra: a identidade dele é conferida explicitamente na regra da OS.
        // Ocorrência: o engenheiro de segurança que assina pode ser de outra obra (23/11/2026).
        var ehOcorrencia = documento.EntidadeTipo == "Acidente";
        var trabalhador = await (comoInstrutor || comoTecnicoOs || ehOcorrencia || comoResponsavelSst ? _db.Trabalhadores.IgnoreQueryFilters() : _db.Trabalhadores)
            .Include(t => t.Funcao).FirstAsync(t => t.Id == resultado.TrabalhadorId, ct);
        var permiteDuplaAssinaturaTecnicoEpi = documento.EntidadeTipo == "EntregaEpi"
            && FuncaoSstClassifier.EhTecnicoSeguranca(trabalhador.Funcao?.Nome);
        var novoEhAssinaturaDeResponsavel = EhAssinaturaDeResponsavel(resultado.Metodo);
        var jaAssinou = await _db.DocumentoSignatarios.AnyAsync(
            s => s.DocumentoAssinaturaId == documento.Id
                && s.TrabalhadorId == resultado.TrabalhadorId
                && s.Papel == papel
                && (!permiteDuplaAssinaturaTecnicoEpi
                    || (s.MetodoAutenticacao == MetodoAutenticacaoAssinatura.SessaoLogada) == novoEhAssinaturaDeResponsavel), ct);
        if (jaAssinou)
            throw new InvalidOperationException("Este trabalhador já assinou este documento.");

        // O instrutor não é o dono do certificado: a conferência "a digital é do dono do documento" não vale
        // para ele (a identidade dele já foi conferida contra o instrutor da turma antes do registro).
        if (comoResponsavelSst && !FuncaoSstClassifier.EhTecnicoSeguranca(trabalhador.Funcao?.Nome)
            && !FuncaoSstClassifier.EhEngenheiroSeguranca(trabalhador.Funcao?.Nome))
            throw new InvalidOperationException("O rosto reconhecido não é de um Técnico ou Engenheiro de Segurança.");

        if (!comoInstrutor && !comoTecnicoOs && !comoResponsavelSst)
            await GarantirQueEhOSignatarioEsperadoAsync(documento, resultado, trabalhador, ct);

        // Regras específicas de Inspeção/Patrulha de Segurança (pedido do usuário, 01/09) — o Motor
        // de Assinatura é genérico (qualquer trabalhador assina DDS/PT/EPI), então essas duas
        // restrições só valem quando a origem é uma Inspecao: (1) assinatura única — a primeira
        // assinatura já fecha o documento pra novas assinaturas; (2) só Técnico ou Engenheiro de
        // Segurança podem ser o signatário, verificado pela Função cadastrada do trabalhador.
        if (documento.EntidadeTipo == nameof(Inspecao))
        {
            var jaTemAssinatura = await _db.DocumentoSignatarios.AnyAsync(s => s.DocumentoAssinaturaId == documento.Id, ct);
            if (jaTemAssinatura)
                throw new InvalidOperationException("Esta inspeção já foi assinada — a Patrulha de Segurança aceita apenas uma assinatura.");

            if (!FuncaoPodeAssinarInspecao(trabalhador.Funcao?.Nome))
                throw new InvalidOperationException("Apenas Técnico de Segurança ou Engenheiro de Segurança podem assinar inspeções.");
        }

        // Ocorrência (acidente, incidente, quase acidente): assinam o Técnico de Segurança e o Engenheiro de Segurança,
        // uma vez cada (04/11: só uma assinatura; 23/11/2026: as duas). O documento fecha quando as duas estão lá.
        if (ehOcorrencia)
        {
            var papelOcorrencia = Acidentes.AssinaturasOcorrencia.Classificar(trabalhador.Funcao?.Nome)
                ?? throw new InvalidOperationException("Apenas Técnico de Segurança ou Engenheiro de Segurança podem assinar a ocorrência.");
            var situacao = await Acidentes.AssinaturasOcorrencia.ObterAsync(_db, documento.Id, ct);
            if (papelOcorrencia == Acidentes.AssinaturasOcorrencia.Papel.Tecnico && situacao.TecnicoAssinou)
                throw new InvalidOperationException("Esta ocorrência já tem a assinatura do técnico de segurança.");
            if (papelOcorrencia == Acidentes.AssinaturasOcorrencia.Papel.Engenheiro && situacao.EngenheiroAssinou)
                throw new InvalidOperationException("Esta ocorrência já tem a assinatura do engenheiro de segurança.");
        }

        if (documento.EntidadeTipo == OrdemServico.EntidadeTipoAssinatura)
            await GarantirOrdemAssinaturaOsAsync(documento, resultado, trabalhador, papel, ct);

        var operadorUsuarioId = await ObterOperadorAsync(ct);
        var signatario = new DocumentoSignatario
        {
            DocumentoAssinaturaId = documento.Id,
            TrabalhadorId = resultado.TrabalhadorId,
            MetodoAutenticacao = resultado.Metodo,
            Papel = papel,
            AssinadoEm = DateTime.UtcNow,
            // Se o chamador não repassou o IP (presença no DDS, encerramento de turma...), usa o da
            // requisição em andamento: o IP é parte da evidência e não pode ficar em branco.
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? _clienteIp?.ObterIp() : ipAddress,
            DispositivoAgenteId = resultado.DispositivoAgenteId,
            UserAgent = Truncar(string.IsNullOrWhiteSpace(userAgent) ? _clienteIp?.ObterUserAgent() : userAgent, 300),
            ValidacaoModelo = Truncar(resultado.ValidacaoModelo, 60),
            ValidacaoGrupoId = Truncar(resultado.ValidacaoGrupoId, 80),
            ValidacaoRequisicaoId = Truncar(resultado.ValidacaoRequisicaoId, 80),
            ConfiancaAutenticacao = resultado.Confianca is { } c ? Math.Round(c, 2) : null,
            CapturadaEmDeclarada = CapturaDeclaradaRelevante(resultado.CapturadaEmDeclarada),
            OperadorUsuarioId = operadorUsuarioId,
        };
        var local = (localizacao ?? new LocalizacaoAssinatura(StatusLocalizacaoAssinatura.NaoInformada)).Normalizada();
        signatario.LocalizacaoStatus = local.Status;
        signatario.Latitude = local.Latitude;
        signatario.Longitude = local.Longitude;
        signatario.PrecisaoMetros = local.PrecisaoMetros;
        // Evidência visual: foto do rosto (facial) ou imagem da impressão lida pelo leitor (digital).
        if (resultado.Metodo is MetodoAutenticacaoAssinatura.ReconhecimentoFacial or MetodoAutenticacaoAssinatura.Biometria
            && fotoEvidenciaConteudo is { Length: > 0 })
        {
            signatario.FotoEvidenciaConteudo = fotoEvidenciaConteudo;
            signatario.FotoEvidenciaContentType = string.IsNullOrWhiteSpace(fotoEvidenciaContentType)
                ? "image/jpeg"
                : fotoEvidenciaContentType;
            signatario.FotoEvidenciaHash = Convert.ToHexString(SHA256.HashData(fotoEvidenciaConteudo));
        }
        _db.DocumentoSignatarios.Add(signatario);

        await _auditoria.RegistrarAsync(
            "Assinatura.Registrada",
            documento.EntidadeTipo,
            documento.EntidadeId,
            usuarioId: operadorUsuarioId,
            trabalhadorId: trabalhador.Id,
            dadosDepois: new { DocumentoAssinaturaId = documento.Id, TrabalhadorId = trabalhador.Id, TrabalhadorNome = trabalhador.Nome, signatario.MetodoAutenticacao, signatario.AssinadoEm },
            ct);

        await _db.SaveChangesAsync(ct);

        // Inspeção aceita uma assinatura só: assinada, está concluída — fecha o documento na hora. A OS
        // fecha com a assinatura do técnico, que é sempre a última.
        var fechaAgora = documento.EntidadeTipo == nameof(Inspecao)
            || (ehOcorrencia && (await Acidentes.AssinaturasOcorrencia.ObterAsync(_db, documento.Id, ct)).Completa)
            || (documento.EntidadeTipo == OrdemServico.EntidadeTipoAssinatura && papel == PapelAssinatura.TecnicoSegurancaOs)
            // OS do próprio técnico/engenheiro de segurança: a assinatura dele como dono já fecha a OS.
            || (documento.EntidadeTipo == OrdemServico.EntidadeTipoAssinatura && papel != PapelAssinatura.TecnicoSegurancaOs
                && TecnicoOrdemServicoRegra.DonoDispensaTecnico(trabalhador.Funcao?.Nome));
        if (fechaAgora && _mediator is not null)
            await FinalizacaoAutomaticaDocumento.TentarAsync(_db, _mediator, _logger, documento.Id, ct);

        return new DocumentoSignatarioDto(trabalhador.Id, trabalhador.Nome, signatario.MetodoAutenticacao, signatario.AssinadoEm, signatario.IpAddress, signatario.Papel);
    }

    // Papel da pessoa na APR, na ordem: elaboração, supervisão, envolvido — o primeiro que ela ainda não
    // assinou (a mesma pessoa pode elaborar e estar na equipe). Fora da APR: recusa.
    private async Task<PapelAssinatura?> PapelNaAprAsync(Guid aprId, Guid trabalhadorId, CancellationToken ct)
    {
        var apr = await _db.Aprs.AsNoTracking().IgnoreQueryFilters()
            .Where(a => a.Id == aprId)
            .Select(a => new { a.ElaboradorTrabalhadorId, a.SupervisorTrabalhadorId })
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("APR não encontrada.");
        var envolvido = await _db.AprResponsaveis.AnyAsync(r => r.AprId == aprId && r.TrabalhadorId == trabalhadorId, ct);
        var papeis = new List<PapelAssinatura?>();
        if (apr.ElaboradorTrabalhadorId == trabalhadorId) papeis.Add(PapelAssinatura.AprElaboracao);
        if (apr.SupervisorTrabalhadorId == trabalhadorId) papeis.Add(PapelAssinatura.AprSupervisao);
        if (envolvido) papeis.Add(null);
        if (papeis.Count == 0)
            throw new InvalidOperationException("Esta pessoa não está entre os responsáveis ou envolvidos desta APR — a assinatura não foi registrada.");

        var jaAssinados = await _db.DocumentoSignatarios
            .Where(s => s.DocumentoAssinatura!.EntidadeTipo == nameof(Apr) && s.DocumentoAssinatura.EntidadeId == aprId && s.TrabalhadorId == trabalhadorId)
            .Select(s => s.Papel)
            .ToListAsync(ct);
        return papeis.FirstOrDefault(p => !jaAssinados.Contains(p), papeis[0]);
    }

    private async Task<Guid?> ObterOperadorAsync(CancellationToken ct)
    {
        var oid = _clienteIp?.ObterAzureAdObjectId();
        if (oid is null)
            return null;
        return await _db.Usuarios.Where(u => u.AzureAdObjectId == oid).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct);
    }

    // Só guarda a hora declarada quando ela conta algo: foto enviada mais de 1 minuto depois de tirada (fila
    // offline). Hora no futuro (relógio do aparelho errado) é descartada.
    private static DateTime? CapturaDeclaradaRelevante(DateTime? declarada)
    {
        if (declarada is null)
            return null;
        var utc = declarada.Value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(declarada.Value, DateTimeKind.Utc)
            : declarada.Value.ToUniversalTime();
        var agora = DateTime.UtcNow;
        return utc > agora.AddMinutes(5) || agora - utc < TimeSpan.FromMinutes(1) ? null : utc;
    }

    // Nome da Função é texto livre no cadastro (não existe um "tipo de função" fechado no sistema —
    // ver Funcao.cs) — comparação por prefixo normalizado (sem acento/caixa) pra tolerar variações
    // como "Técnico de Segurança do Trabalho" ou "Engenheiro de Segurança Sênior", sem depender de
    // um nome cadastrado byte a byte igual. Lista fechada às duas funções indicadas pelo usuário
    // (01/09); qualquer outra função (mesmo "de segurança") fica de fora até ele pedir para incluir.
    // Confere se quem a biometria identificou é mesmo a pessoa de quem o documento trata.
    //
    // Sem isto, o registro aceitava qualquer trabalhador identificado: se o reconhecimento facial
    // devolvesse um colega parecido acima do limiar, a entrega de EPI do Gabriel ficava assinada em
    // nome desse colega — registro errado numa peça com valor juridico. O risco ficou concreto em
    // 24/09, quando o Azure devolveu um candidato para alguem que sequer tinha cadastro facial (o
    // identify sempre retorna o mais parecido acima de 50%); quem barrou foi o limiar de confianca,
    // que e a ultima linha, nao a unica que deveria existir.
    //
    // Vale so para os metodos que identificam a PESSOA (facial e digital). SessaoLogada fica de
    // fora de proposito: ali quem assina é o responsavel/instrutor logado, que legitimamente nao é
    // o trabalhador do documento.
    //
    // Tipos sem dono unico (SessaoTreinamento, onde cada participante assina; Inspecao, que tem
    // regra propria por Funcao logo acima; APR/PT, assinadas pela equipe) nao entram: para eles nao
    // existe "o signatario esperado", e restringir quebraria fluxo legitimo.
    private async Task GarantirQueEhOSignatarioEsperadoAsync(
        DocumentoAssinatura documento, ResultadoAutenticacaoAssinatura resultado, Trabalhador identificado, CancellationToken ct)
    {
        if (resultado.Metodo == MetodoAutenticacaoAssinatura.SessaoLogada)
            return;

        var trabalhadorEsperadoId = documento.EntidadeTipo switch
        {
            "EntregaEpi" or "DevolucaoEpi" => await _db.EntregasEpi
                .Where(e => e.Id == documento.EntidadeId).Select(e => (Guid?)e.TrabalhadorId).FirstOrDefaultAsync(ct),
            "EntregaUniforme" => await _db.EntregasUniforme
                .Where(e => e.Id == documento.EntidadeId).Select(e => (Guid?)e.TrabalhadorId).FirstOrDefaultAsync(ct),
            "OrdemServico" => await _db.OrdensServico.IgnoreQueryFilters()
                .Where(o => o.Id == documento.EntidadeId).Select(o => (Guid?)o.TrabalhadorId).FirstOrDefaultAsync(ct),
            "Treinamento" => await _db.Treinamentos
                .Where(t => t.Id == documento.EntidadeId).Select(t => (Guid?)t.TrabalhadorId).FirstOrDefaultAsync(ct),
            // A ficha consolidada é do próprio trabalhador: a entidade É ele.
            "FichaEpiTrabalhador" => documento.EntidadeId,
            // O termo também é do próprio trabalhador.
            "TermoCompromissoEpi" => documento.EntidadeId,
            _ => null,
        };

        // Documento pessoal cuja origem sumiu (excluída ou nunca existiu): antes virava "qualquer um assina"
        // (auditoria 19/10, A14). Agora recusa.
        var ehDocumentoPessoal = documento.EntidadeTipo is "EntregaEpi" or "DevolucaoEpi" or "EntregaUniforme" or "Treinamento" or "OrdemServico";
        if (trabalhadorEsperadoId is null && ehDocumentoPessoal)
            throw new KeyNotFoundException("Registro de origem do documento não encontrado.");

        if (trabalhadorEsperadoId is null || trabalhadorEsperadoId == identificado.Id)
            return;

        var nomeEsperado = await _db.Trabalhadores
            .Where(t => t.Id == trabalhadorEsperadoId.Value)
            .Select(t => t.Nome)
            .FirstOrDefaultAsync(ct);

        var comoFoiIdentificado = resultado.Metodo == MetodoAutenticacaoAssinatura.ReconhecimentoFacial
            ? "O rosto reconhecido"
            : "A digital lida";

        throw new InvalidOperationException(
            $"{comoFoiIdentificado} é de {identificado.Nome}, mas este documento é de {nomeEsperado ?? "outro trabalhador"} — " +
            "a assinatura não foi registrada. Confirme que quem está assinando é a pessoa certa; " +
            "se for, o cadastro biométrico de um dos dois precisa ser refeito.");
    }

    // Ordem de Serviço (16/11): o funcionário assina primeiro, por digital ou facial; depois o técnico, também por
    // digital ou facial, com o papel TecnicoSegurancaOs. Quem pode ser o técnico depende de a OS estar dentro de uma
    // integração (só o instrutor dela) ou fora (técnico/engenheiro de segurança da obra da OS) — ver TecnicoOrdemServicoRegra.
    // A sessão logada já foi recusada acima; as assinaturas antigas por login só são lidas (AssinaturasOrdemServico).
    private async Task GarantirOrdemAssinaturaOsAsync(
        DocumentoAssinatura documento, ResultadoAutenticacaoAssinatura resultado, Trabalhador assinante, PapelAssinatura? papel, CancellationToken ct)
    {
        if (papel != PapelAssinatura.TecnicoSegurancaOs)
            return;

        var contexto = await TecnicoOrdemServicoRegra.CarregarContextoPorOsAsync(_db, documento.EntidadeId, ct);
        TecnicoOrdemServicoRegra.GarantirIdentidade(contexto, assinante, resultado.Metodo);
        if (!await _db.DocumentoSignatarios.AnyAsync(s => s.DocumentoAssinaturaId == documento.Id && s.TrabalhadorId == contexto.FuncionarioId, ct))
            throw new InvalidOperationException("O funcionário assina primeiro. Colha a digital ou a facial dele antes da assinatura do técnico.");
        if (await _db.DocumentoSignatarios.AnyAsync(s => s.DocumentoAssinaturaId == documento.Id
                && (s.Papel == PapelAssinatura.TecnicoSegurancaOs || s.MetodoAutenticacao == MetodoAutenticacaoAssinatura.SessaoLogada), ct))
            throw new InvalidOperationException("Esta Ordem de Serviço já tem a assinatura do técnico de segurança.");
    }

    private static bool FuncaoPodeAssinarInspecao(string? nomeFuncao)
    {
        // Mesmo critério do resto do sistema, que aceita função abreviada ("Tec. Segurança Do Trabalho").
        return FuncaoSstClassifier.EhTecnicoSeguranca(nomeFuncao) || FuncaoSstClassifier.EhEngenheiroSeguranca(nomeFuncao);
    }

    private static bool MesmoPapelDeAssinatura(MetodoAutenticacaoAssinatura existente, MetodoAutenticacaoAssinatura novo)
    {
        return EhAssinaturaDeResponsavel(existente) == EhAssinaturaDeResponsavel(novo);
    }

    private static bool EhAssinaturaDeResponsavel(MetodoAutenticacaoAssinatura metodo)
    {
        return metodo == MetodoAutenticacaoAssinatura.SessaoLogada;
    }

    private static string? Truncar(string? texto, int max) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Length <= max ? texto : texto[..max];
}
