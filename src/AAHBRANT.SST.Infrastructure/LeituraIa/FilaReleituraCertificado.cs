using System.Threading.Channels;
using AAHBRANT.SST.Application.Treinamentos.NumeroCertificadoIa;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Infrastructure.LeituraIa;

// Releitura automática do nº do certificado (18/12/2026): certificado anexado a treinamento sem número entra nesta
// fila em memória e é lido pela IA logo depois, sem segurar o envio do arquivo. Só a Api consome (mesmo desenho da
// FilaLeituraIa). Se a Api reiniciar com itens na fila, eles ficam para o botão "Ler com IA" da tela.
public class FilaReleituraCertificado : IFilaReleituraCertificado
{
    private readonly Channel<Guid> _canal = Channel.CreateUnbounded<Guid>();

    public ChannelReader<Guid> Leitor => _canal.Reader;

    public ValueTask EnfileirarAsync(Guid treinamentoId, CancellationToken ct = default) => _canal.Writer.WriteAsync(treinamentoId, ct);
}

public class ReleituraCertificadoBackgroundService : BackgroundService
{
    private readonly FilaReleituraCertificado _fila;
    private readonly IServiceScopeFactory _escopos;
    private readonly ILogger<ReleituraCertificadoBackgroundService> _logger;

    public ReleituraCertificadoBackgroundService(FilaReleituraCertificado fila, IServiceScopeFactory escopos,
        ILogger<ReleituraCertificadoBackgroundService> logger)
    {
        _fila = fila;
        _escopos = escopos;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var treinamentoId in _fila.Leitor.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var escopo = _escopos.CreateScope();
                await escopo.ServiceProvider.GetRequiredService<LeitorNumeroCertificado>().LerAsync(treinamentoId, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Erro ao reler com IA o certificado do treinamento {TreinamentoId}", treinamentoId);
            }
        }
    }
}
