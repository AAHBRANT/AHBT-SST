using System.Text.Json;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Cameras.Commands;

// Quadro enviado pelo agente instalado na obra, sem usuário logado. Devolve nulo quando o agente não se
// autentica (segredo ausente/errado, agente inexistente, revogado ou de obra inativa): o controller responde 401.
// CapturadaEmUtc é o horário real do quadro (o agente o guarda quando fica sem internet).
public record AnalisarQuadroAgenteCameraCommand(
    Guid AgenteId, string? Segredo, string? VersaoAgente, Guid CameraId, byte[] Imagem, DateTime CapturadaEmUtc)
    : IRequest<ResultadoQuadroDto?>;

public class AnalisarQuadroAgenteCameraCommandValidator : AbstractValidator<AnalisarQuadroAgenteCameraCommand>
{
    public AnalisarQuadroAgenteCameraCommandValidator()
    {
        RuleFor(x => x.CameraId).NotEmpty();
        // Mesmas regras de AnalisarQuadroCameraCommand (4 MB, JPEG).
        RuleFor(x => x.Imagem)
            .NotEmpty()
            .Must(i => i.Length <= AnalisarQuadroCameraCommandValidator.TamanhoMaximoBytes).WithMessage("A imagem excede o tamanho máximo de 4 MB.")
            .Must(i => i.Length >= 2 && i[0] == 0xFF && i[1] == 0xD8).WithMessage("A imagem precisa estar em JPEG.");
    }
}

public class AnalisarQuadroAgenteCameraCommandHandler : IRequestHandler<AnalisarQuadroAgenteCameraCommand, ResultadoQuadroDto?>
{
    // O contato só é regravado a cada 30 s (ou quando a versão muda): vários quadros por segundo da mesma
    // obra disputariam a mesma linha do agente à toa. O mesmo vale para o registro do último quadro da câmera.
    public static readonly TimeSpan IntervaloGravacaoContato = ContatoAgenteCamera.IntervaloGravacao;

    private readonly IAppDbContext _db;
    private readonly IAgenteCameraAutenticador _autenticador;
    private readonly ICurrentUserService _usuarioAtual;
    private readonly ISender _mediator;
    private readonly ILogger<AnalisarQuadroAgenteCameraCommandHandler> _logger;
    private readonly TimeProvider _relogio;

    public AnalisarQuadroAgenteCameraCommandHandler(
        IAppDbContext db,
        IAgenteCameraAutenticador autenticador,
        ICurrentUserService usuarioAtual,
        ISender mediator,
        ILogger<AnalisarQuadroAgenteCameraCommandHandler> logger,
        TimeProvider relogio)
    {
        _db = db;
        _autenticador = autenticador;
        _usuarioAtual = usuarioAtual;
        _mediator = mediator;
        _logger = logger;
        _relogio = relogio;
    }

    public async Task<ResultadoQuadroDto?> Handle(AnalisarQuadroAgenteCameraCommand request, CancellationToken ct)
    {
        var agente = await _autenticador.ValidarAsync(request.AgenteId, request.Segredo, ct);
        if (agente is null) return null;

        // Rota anônima com o Entra ligado: o EscopoPorObraMiddleware deixa o escopo ZERADO e os filtros globais
        // (Camera, OcorrenciaEpiCamera, Trabalhador, Obra, AreaSst...) escondem tudo. Só quebra em produção/hml,
        // não em dev. Com o segredo validado, o escopo desta requisição é a obra do agente, e só ela.
        _usuarioAtual.DefinirEscopo(temAcessoGlobal: false, new[] { agente.ObraId });

        await ContatoAgenteCamera.RegistrarAsync(_db, agente, request.VersaoAgente, _logger, ct);

        var camera = await _db.Cameras.FirstOrDefaultAsync(c => c.Id == request.CameraId && c.ObraId == agente.ObraId, ct)
            ?? throw new KeyNotFoundException($"Câmera {request.CameraId} não encontrada.");

        // Câmera IP cadastrada no servidor (tem equipamento): só o agente dono do equipamento pode enviar o quadro dela, e só se
        // ela for de fonte Rtsp. Câmera SEM equipamento é a do modo por arquivo local (etapas 1-2: o agente lê a lista do próprio
        // arquivo e a câmera no servidor é uma Camera comum, do navegador): segue valendo só a regra da obra, como sempre.
        if (camera.EquipamentoCameraId is { } equipamentoId)
        {
            var doAgente = camera.Fonte == FonteCamera.Rtsp && await _db.EquipamentosCamera.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(e => e.Id == equipamentoId && e.Ativo && e.ObraId == agente.ObraId && e.AgenteCameraId == agente.Id, ct);
            if (!doAgente) throw new KeyNotFoundException($"Câmera {request.CameraId} não encontrada.");
        }

        await RegistrarQuadroRecebidoAsync(camera, request.CapturadaEmUtc, ct);

        // Quadro idempotente por (câmera, captura): o reenvio do mesmo quadro (agente desistiu da resposta, 503) não é analisado
        // nem cobrado de novo. Daqui em diante nada usa o token da requisição: a análise termina mesmo que o agente desista, e o
        // reenvio recebe o resultado guardado. O orçamento de tempo da IA (ClaudeAnalisadorEpiImagem) garante o término.
        var reserva = await ReservarQuadroAsync(camera, request.CapturadaEmUtc);
        if (reserva.Resposta is { } pronta) return pronta;
        var linha = reserva.Linha!;

        ResultadoQuadroDto resultado;
        try
        {
            // Quadro do agente pode ter ficado guardado sem internet: o alerta sai com o horário real da captura.
            resultado = await _mediator.Send(
                new AnalisarQuadroCameraCommand(request.CameraId, request.Imagem, request.CapturadaEmUtc, PermitirQuadroAtrasado: true),
                CancellationToken.None);
        }
        catch
        {
            // Falha (inclusive o conflito que vira 503): a linha sai, para o reenvio processar de novo.
            await LiberarQuadroAsync(linha);
            throw;
        }

        // Só análise que de fato aconteceu fica guardada. Falha da IA, teto diário e "ignorado" (outro quadro da câmera no mesmo
        // segundo) não gravaram nada: a linha sai e um reenvio é processado normalmente.
        if (resultado.Situacao is SituacaoQuadro.Limpo or SituacaoQuadro.Ocorrencia)
            await ConcluirQuadroAsync(linha, resultado);
        else
            await LiberarQuadroAsync(linha);
        return resultado;
    }

    // Análise "em andamento" há mais que isto é de uma réplica que caiu: o reenvio assume a linha e processa. Bem acima do
    // orçamento do servidor (~85 s, ver ClaudeAnalisadorEpiImagem).
    public static readonly TimeSpan TempoMaximoEmAndamento = TimeSpan.FromMinutes(3);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static ResultadoQuadroDto Ignorado() => new(SituacaoQuadro.Ignorado, null, false, 0, 0, 0);

    // Linha = esta requisição analisa o quadro; Resposta = o quadro já foi (ou está sendo) analisado e esta é a resposta.
    private sealed record Reserva(QuadroAnalisadoCamera? Linha, ResultadoQuadroDto? Resposta);

    // Insere a linha EmAndamento. A chave já existe (índice único, qualquer réplica): Concluido devolve o resultado guardado;
    // EmAndamento recente devolve "ignorado"; EmAndamento antigo é assumido por gravação condicional (IniciadoEmUtc é token de
    // concorrência: se outra réplica assumiu antes, esta perde e devolve "ignorado").
    private async Task<Reserva> ReservarQuadroAsync(Camera camera, DateTime capturadaEmUtc)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            var agora = _relogio.GetUtcNow().UtcDateTime;
            var linha = new QuadroAnalisadoCamera
            {
                ObraId = camera.ObraId,
                CameraId = camera.Id,
                CapturadaEmUtc = capturadaEmUtc,
                Estado = EstadoQuadroAnalisadoCamera.EmAndamento,
                IniciadoEmUtc = agora,
            };
            _db.QuadrosAnalisadosCamera.Add(linha);
            try
            {
                await _db.SaveChangesAsync(CancellationToken.None);
                return new Reserva(linha, null);
            }
            catch (DbUpdateException)
            {
                _db.DescartarAlteracoesPendentes();
                var existente = await _db.QuadrosAnalisadosCamera.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(q => q.CameraId == camera.Id && q.CapturadaEmUtc == capturadaEmUtc, CancellationToken.None);
                // A linha que barrou a inserção já saiu (a análise dela falhou): tenta inserir de novo, uma vez.
                if (existente is null)
                {
                    if (tentativa >= 2) throw;
                    continue;
                }

                if (existente.Estado == EstadoQuadroAnalisadoCamera.Concluido)
                {
                    _logger.LogInformation("Quadro repetido da câmera {CameraId} ({CapturadaEm:o}): resultado guardado devolvido.", camera.Id, capturadaEmUtc);
                    return new Reserva(null, LerResultado(existente.ResultadoJson) ?? Ignorado());
                }

                if (agora - existente.IniciadoEmUtc < TempoMaximoEmAndamento)
                    return new Reserva(null, Ignorado());

                existente.IniciadoEmUtc = agora;
                try
                {
                    await _db.SaveChangesAsync(CancellationToken.None);
                    _logger.LogWarning("Análise do quadro da câmera {CameraId} ({CapturadaEm:o}) parada há mais de {Minutos} min: retomada.",
                        camera.Id, capturadaEmUtc, TempoMaximoEmAndamento.TotalMinutes);
                    return new Reserva(existente, null);
                }
                catch (DbUpdateConcurrencyException)
                {
                    _db.DescartarAlteracoesPendentes();
                    return new Reserva(null, Ignorado());
                }
            }
        }
    }

    // Lê a linha de novo do banco (o rastreamento é descartado antes: o que a análise deixou pendente não pode ir junto) e só
    // grava se ela ainda é desta requisição (mesmo IniciadoEmUtc). Falha aqui não derruba a resposta: a análise já aconteceu.
    private async Task ConcluirQuadroAsync(QuadroAnalisadoCamera minha, ResultadoQuadroDto resultado)
    {
        var json = JsonSerializer.Serialize(ResultadoGuardado.De(resultado), Json);
        if (json.Length > 2000)
        {
            await LiberarQuadroAsync(minha);
            return;
        }

        try
        {
            var linha = await ObterSeAindaMinhaAsync(minha);
            if (linha is null) return;
            linha.Estado = EstadoQuadroAnalisadoCamera.Concluido;
            linha.ConcluidoEmUtc = _relogio.GetUtcNow().UtcDateTime;
            linha.ResultadoJson = json;
            await _db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _db.DescartarAlteracoesPendentes();
            _logger.LogWarning(ex, "Resultado do quadro da câmera {CameraId} não guardado.", minha.CameraId);
        }
    }

    // Exclusão FÍSICA (a lógica deixaria a chave ocupada no índice único). Nunca lança: quem chama pode estar repassando outra
    // exceção. Se falhar, a linha fica EmAndamento e o reenvio a assume depois de TempoMaximoEmAndamento.
    private async Task LiberarQuadroAsync(QuadroAnalisadoCamera minha)
    {
        try
        {
            var linha = await ObterSeAindaMinhaAsync(minha);
            if (linha is null) return;
            _db.MarcarExclusaoFisica(linha);
            await _db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _db.DescartarAlteracoesPendentes();
            _logger.LogWarning(ex, "Registro do quadro da câmera {CameraId} não liberado.", minha.CameraId);
        }
    }

    private async Task<QuadroAnalisadoCamera?> ObterSeAindaMinhaAsync(QuadroAnalisadoCamera minha)
    {
        _db.DescartarAlteracoesPendentes();
        var linha = await _db.QuadrosAnalisadosCamera.IgnoreQueryFilters()
            .FirstOrDefaultAsync(q => q.Id == minha.Id, CancellationToken.None);
        return linha is not null && linha.Estado == EstadoQuadroAnalisadoCamera.EmAndamento && linha.IniciadoEmUtc == minha.IniciadoEmUtc
            ? linha
            : null;
    }

    private ResultadoQuadroDto? LerResultado(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<ResultadoGuardado>(json, Json)?.ParaDto();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Resultado guardado de quadro ilegível.");
            return null;
        }
    }

    // O que fica guardado da resposta: tudo menos TrabalhadorNome (dado pessoal; o reenvio volta sem o nome).
    private sealed record ResultadoGuardado(string Situacao, Guid? OcorrenciaId, bool AlertaEnviado, int Pessoas, int SemCapacete, int SemColete,
        Guid? TrabalhadorId, bool Repetida, int CapaceteNaoAvaliavel, int ColeteNaoAvaliavel, int SemOculos, int OculosNaoAvaliavel,
        bool AvisoCorCapacete)
    {
        public static ResultadoGuardado De(ResultadoQuadroDto r) => new(r.Situacao, r.OcorrenciaId, r.AlertaEnviado, r.Pessoas, r.SemCapacete,
            r.SemColete, r.TrabalhadorId, r.Repetida, r.CapaceteNaoAvaliavel, r.ColeteNaoAvaliavel, r.SemOculos, r.OculosNaoAvaliavel,
            r.AvisoCorCapacete);

        public ResultadoQuadroDto ParaDto() => new(Situacao, OcorrenciaId, AlertaEnviado, Pessoas, SemCapacete, SemColete,
            TrabalhadorId, TrabalhadorNome: null, Repetida, CapaceteNaoAvaliavel, ColeteNaoAvaliavel, SemOculos, OculosNaoAvaliavel,
            AvisoCorCapacete);
    }

    // Só anota que o quadro chegou (a situação "Recebendo imagem" sai daqui). Falha aqui nunca derruba a análise.
    // O horário do quadro é o da CAPTURA quando ele veio atrasado (fila offline do agente): "última foto" não pode mostrar a hora
    // em que a internet voltou. Quadro mais antigo que o último já registrado nunca recua esse horário.
    private async Task RegistrarQuadroRecebidoAsync(Camera camera, DateTime capturadaEmUtc, CancellationToken ct)
    {
        var agora = _relogio.GetUtcNow().UtcDateTime;
        var atrasado = agora - capturadaEmUtc > AnalisarQuadroCameraCommandHandler.ToleranciaQuadroAtrasado;
        var momento = atrasado ? capturadaEmUtc : agora;
        var recente = camera.UltimoQuadroRecebidoEmUtc is { } ultimo && momento - ultimo < IntervaloGravacaoContato;
        if (recente && camera.SituacaoConexao == SituacaoConexaoCamera.RecebendoImagem) return;

        camera.UltimoQuadroRecebidoEmUtc = camera.UltimoQuadroRecebidoEmUtc is { } anterior && anterior > momento ? anterior : momento;
        camera.SituacaoConexao = SituacaoConexaoCamera.RecebendoImagem;
        camera.MensagemConexao = null;
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Último quadro da câmera {CameraId} não registrado.", camera.Id);
            _db.DescartarAlteracoesPendentes();
        }
    }
}
