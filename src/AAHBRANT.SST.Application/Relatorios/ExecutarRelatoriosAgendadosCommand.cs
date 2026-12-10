using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Relatorios;

// Chamado pelo Worker a cada poucos minutos. Às 08:00 (horário de Brasília) ou depois, uma vez por dia, dispara a
// lista de presença dos DDS ainda não informados. Se o Worker estiver fora do ar às 08:00, o disparo acontece
// assim que ele voltar, no mesmo dia. Com RelatorioPresenca:ConfrontoPonto ligado, TODA chamada também publica os
// DDS fechados há mais de AtrasoMinutosAposFechamento (com o confronto do ponto); essa rodada não passa pela trava
// "uma vez por dia": quem garante uma publicação por DDS é a ChaveUnica. Uma falha nessa rodada é registrada e não
// impede o disparo diário. Sem grupo de Telegram dedicado (ITelegramResumoService.DestinoDedicadoParaResumo = false)
// o confronto vale como DESLIGADO: sem gatilho novo, sem leitura do ponto, lista às 08:00 como antes, e um aviso no
// log por rodada. Devolve quantos foram publicados.
public record ExecutarRelatoriosAgendadosCommand(DateTime? AgoraBrasilia = null) : IRequest<int>;

public class ExecutarRelatoriosAgendadosCommandHandler : IRequestHandler<ExecutarRelatoriosAgendadosCommand, int>
{
    public static readonly TimeSpan HorarioDaListaDePresenca = new(8, 0, 0);

    private readonly IAppDbContext _db;
    private readonly IMediator _mediator;
    private readonly ConfrontoPontoOpcoes _confronto;
    private readonly ITelegramResumoService _telegram;
    private readonly ILogger<ExecutarRelatoriosAgendadosCommandHandler> _logger;

    public ExecutarRelatoriosAgendadosCommandHandler(
        IAppDbContext db, IMediator mediator, IOptions<ConfrontoPontoOpcoes> confronto,
        ITelegramResumoService telegram, ILogger<ExecutarRelatoriosAgendadosCommandHandler> logger)
    {
        _db = db;
        _mediator = mediator;
        _confronto = confronto.Value;
        _telegram = telegram;
        _logger = logger;
    }

    public async Task<int> Handle(ExecutarRelatoriosAgendadosCommand request, CancellationToken ct)
    {
        var agora = request.AgoraBrasilia ?? FusoBrasilia.Agora();

        // Desligado ou em pausa na tela Envios agendados: nada sai, nem o gatilho após o fechamento.
        var regra = await EnviosAgendados.ObterRegraAsync(_db, TipoRelatorio.ListaPresencaDds, ct);
        if (!regra.RodaNoDia(agora.Date)) return 0;

        var confrontoAtivo = _confronto.AtivoEm(agora);
        if (confrontoAtivo && !_telegram.DestinoDedicadoParaResumo)
        {
            _logger.LogWarning(ConfrontoPontoOpcoes.AvisoSemGrupoDedicado);
            confrontoAtivo = false;
        }

        var aposFechamento = 0;
        if (confrontoAtivo)
        {
            try
            {
                aposFechamento = await _mediator.Send(new GerarListasDePresencaCommand(agora, GatilhoListaPresenca.AposFechamento), ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // O gatilho novo nunca derruba a rodada diária das 08:00 (nem o aviso de vencidos, que o Worker chama
                // em seguida): registra e segue.
                _logger.LogError(ex, "Falha no gatilho da lista de presença após o fechamento do DDS.");
                aposFechamento = 0;
            }
        }

        // Hora escolhida na tela Envios agendados (padrão 08:00).
        if (!regra.HoraDeRodar(agora)) return aposFechamento;

        var hoje = agora.Date;
        if (await _db.ExecucoesRelatorioAgendado.AnyAsync(e => e.Tipo == TipoRelatorio.ListaPresencaDds && e.Data == hoje, ct))
            return aposFechamento;

        // Flag desligada (ou sem grupo dedicado): exatamente o comando de antes (sem horário explícito, gatilho diário).
        var publicados = await _mediator.Send(
            confrontoAtivo ? new GerarListasDePresencaCommand(agora) : new GerarListasDePresencaCommand(), ct);

        _db.ExecucoesRelatorioAgendado.Add(new ExecucaoRelatorioAgendado
        {
            Tipo = TipoRelatorio.ListaPresencaDds,
            Data = hoje,
            ExecutadoEm = DateTime.UtcNow,
            RelatoriosGerados = publicados,
        });
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Outra instância do Worker registrou o disparo de hoje primeiro: está tudo certo.
        }
        return publicados + aposFechamento;
    }
}
