namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Seção "GNesis". ApiKey vem SEMPRE de user-secrets (local) ou secret do container do Worker (servidor).
public class GNesisOptions
{
    public bool Habilitada { get; set; }
    // Simular = true só registra em log o que seria aplicado; não toca no estoque.
    public bool Simular { get; set; } = true;
    public string BaseUrl { get; set; } = "https://api.ahbtec.com.br";
    public string ApiKey { get; set; } = "";
    public int IntervaloPollingMinutos { get; set; } = 15;
    public int JanelaDias { get; set; } = 30;
    // Obrigatório: recebimentos anteriores a esta data já estão na contagem física do estoque.
    public DateTimeOffset? AplicarRecebimentosAPartirDe { get; set; }
    public int PorPagina { get; set; } = 200;
    // Itens ainda sem vínculo só entram (como pendência para vincular) se a descrição contiver uma destas palavras.
    // Palavras inteiras (aceita plural), sem diferenciar acento nem caixa. Só decidem o que aparece para vínculo.
    public string[] PalavrasChaveDescoberta { get; set; } =
    [
        // EPI
        "capacete", "luva", "bota", "botina", "óculos", "protetor", "colete", "cinto de segurança", "máscara",
        "respirador", "avental", "perneira", "mangote", "abafador", "talabarte", "trava-quedas", "trava quedas",
        // Uniforme
        "uniforme", "camisa", "camiseta", "calça", "jaleco", "bermuda",
        // EPC
        "extintor", "cone", "fita zebrada", "guarda-corpo", "guarda corpo", "linha de vida", "placa de sinalização", "rede de proteção"
    ];

    // Peças de obra com nome parecido com EPI. Têm prioridade sobre as palavras acima.
    public string[] PalavrasExcluidasDescoberta { get; set; } =
    [
        "bota-fora", "bota fora", "luva pvc", "luva de pvc", "luva de redução", "luva de união", "luva de correr",
        "luva soldável", "luva roscável", "luva de emenda", "luva de cobre", "luva galvanizada", "luva de aço",
        "luva de ferro", "luva cpvc", "luva de ligação", "luva de compressão"
    ];
}
