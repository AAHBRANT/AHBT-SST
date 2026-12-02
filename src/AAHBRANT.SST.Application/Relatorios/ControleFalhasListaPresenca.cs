namespace AAHBRANT.SST.Application.Relatorios;

// Freio, em memória, para a falha persistente de montagem da lista de presença COM o confronto do ponto: depois de
// MaximoFalhasPorHora falhas de um mesmo DDS na última hora, o gatilho "após o fechamento" deixa de reler o G-RH
// para esse DDS até a falha mais antiga sair da janela (dentro da espera máxima o DDS só fica adiado; passada a
// espera, sai sem o confronto, com o aviso "confronto indisponível").
// Singleton do processo, sem tabela nem migration de propósito: ZERA quando o Worker (ou a API) reinicia. No pior
// caso, um reinício libera até MaximoFalhasPorHora novas leituras do G-RH por DDS. Só guarda o Id do DDS e horários.
public sealed class ControleFalhasListaPresenca
{
    public const int MaximoFalhasPorHora = 3;
    public static readonly TimeSpan Janela = TimeSpan.FromHours(1);

    private readonly object _trava = new();
    private readonly Dictionary<Guid, List<DateTime>> _falhas = new();

    // true = pode tentar de novo com o confronto (e ler o G-RH). agora: horário de Brasília da rodada.
    public bool PodeLerPonto(Guid ddsId, DateTime agora)
    {
        lock (_trava)
        {
            Expirar(agora);
            return !_falhas.TryGetValue(ddsId, out var horarios) || horarios.Count < MaximoFalhasPorHora;
        }
    }

    public void RegistrarFalha(Guid ddsId, DateTime agora)
    {
        lock (_trava)
        {
            Expirar(agora);
            if (!_falhas.TryGetValue(ddsId, out var horarios)) _falhas[ddsId] = horarios = new List<DateTime>();
            horarios.Add(agora);
        }
    }

    // Publicado (com ou sem confronto): esquece as falhas do DDS.
    public void Esquecer(Guid ddsId)
    {
        lock (_trava) _falhas.Remove(ddsId);
    }

    // Remove horários fora da janela (e DDS sem falha recente), para a memória não crescer com o tempo.
    private void Expirar(DateTime agora)
    {
        foreach (var id in _falhas.Keys.ToList())
        {
            var horarios = _falhas[id];
            horarios.RemoveAll(h => agora - h >= Janela);
            if (horarios.Count == 0) _falhas.Remove(id);
        }
    }
}
