namespace AAHBRANT.SST.Application.Relatorios;

// Confronto da batida de ENTRADA do ponto (G-RH) com a presença no DDS, na Lista de Presença
// (seção RelatorioPresenca:ConfrontoPonto do appsettings). Desligado por padrão. Não confundir com
// OpcoesConfrontoPonto (ConfrontoPontoDds.cs), que é só o recorte que a regra pura recebe.
public class ConfrontoPontoOpcoes
{
    public const string Secao = "RelatorioPresenca:ConfrontoPonto";

    // Aviso (sem dado pessoal) quando a flag está ligada mas os resumos não vão para um grupo de Telegram dedicado:
    // nesse caso o confronto é tratado como DESLIGADO (lista às 08:00 do dia seguinte, sem ler o G-RH).
    public const string AvisoSemGrupoDedicado =
        "Confronto do ponto ligado mas sem grupo de Telegram dedicado (Telegram:ResumoChatId vazio ou igual ao " +
        "SuporteChatId/AlertasChatId): a lista de presença segue o disparo diário, sem o confronto.";

    // Liga o confronto no relatório. Com false, a lista sai como hoje, sem consultar o G-RH.
    public bool Habilitado { get; set; }

    // Quanto esperar, depois do fechamento do DDS, para confrontar (o ponto chega ao G-RH com atraso).
    // Valor negativo vale como 0.
    public int AtrasoMinutosAposFechamento { get; set; } = 300;

    // Folga, em minutos, entre o fim do DDS e a batida de entrada antes de sinalizar divergência.
    public int ToleranciaMinutos { get; set; } = 10;

    // Mostra no relatório quem assinou o DDS antes de bater o ponto de entrada.
    public bool MostrarDdsAntesDoPonto { get; set; }

    // Maior atraso esperado entre a batida e a sua chegada ao G-RH. O confronto só vale quando a posição do ponto
    // (última sincronização) já passou do fim do DDS + esta latência; antes disso sai como indisponível, para um
    // ponto desatualizado não acusar "DDS sem ponto". Padrão 245 = maior atraso medido no G-RH de homologação
    // (243 min) com folga.
    public int LatenciaPontoMinutos { get; set; } = 245;

    // Quanto tempo, além do AtrasoMinutosAposFechamento, o gatilho espera o ponto ficar disponível antes de publicar
    // a lista com o aviso "confronto indisponível". Enquanto estiver dentro dessa espera, o DDS não é publicado e é
    // tentado de novo na próxima rodada (a cada 5 minutos).
    public int EsperaMaximaPontoMinutos { get; set; } = 180;

    // Janela do gatilho "após o fechamento": só DDS fechados nos últimos N dias são considerados (limita a consulta
    // da rodada a cada 5 minutos). Valor menor que 1 vale como 1. O DDS que passar da janela sem ter saído volta
    // para o disparo diário das 08:00, SEM o confronto (nunca fica órfão), com um aviso no log.
    public int JanelaDiasGatilho { get; set; } = 7;

    // Opcional (horário de Brasília): o confronto só vale a partir deste momento e só para DDS fechados a partir
    // dele. Permite ligar a flag antes e evita publicar de uma vez DDS antigos quando a funcionalidade entra no ar
    // (mesma ideia de AvisoDocumentosVencidos:InicioEm). Nulo = vale desde que Habilitado for true.
    public DateTime? InicioEm { get; set; }

    public TimeSpan Atraso => TimeSpan.FromMinutes(Math.Max(0, AtrasoMinutosAposFechamento));
    public TimeSpan EsperaMaximaPonto => TimeSpan.FromMinutes(Math.Max(0, EsperaMaximaPontoMinutos));
    public TimeSpan JanelaGatilho => TimeSpan.FromDays(Math.Max(1, JanelaDiasGatilho));

    // Confronto ligado neste momento (Habilitado e já passou do InicioEm).
    public bool AtivoEm(DateTime agoraBrasilia) => Habilitado && (InicioEm is null || agoraBrasilia >= InicioEm.Value);

    // O DDS segue o gatilho "após o fechamento" (com confronto) quando tem EncerradoEm e foi fechado a partir do
    // InicioEm. DDS sem EncerradoEm (anteriores a 07/10/2026) seguem a regra antiga, sem confronto.
    public bool UsaGatilhoAposFechamento(DateTime? encerradoEmBrasilia) =>
        encerradoEmBrasilia is { } fechado && (InicioEm is null || fechado >= InicioEm.Value);
}
