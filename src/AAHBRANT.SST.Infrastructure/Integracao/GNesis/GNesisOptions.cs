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
    public string[] PalavrasChaveDescoberta { get; set; } =
    [
        "capacete", "luva", "bota", "botina", "óculos", "oculos", "protetor", "colete", "cinto de seguran",
        "máscara", "mascara", "respirador", "uniforme", "camisa", "calça", "calca"
    ];
}
