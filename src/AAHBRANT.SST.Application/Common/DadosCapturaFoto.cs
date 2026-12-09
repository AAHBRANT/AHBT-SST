using System.Text.Json;
using AAHBRANT.SST.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Common;

// Snapshot da captura. A obra vem do registro no servidor, nunca do nome enviado pelo cliente.
public record DadosCapturaFoto
{
    public DateTimeOffset? CapturadaEm { get; init; }
    public int? FusoMinutos { get; init; }
    public string Origem { get; init; } = "arquivo";
    public string? Local { get; init; }
    public Guid? RegistroId { get; init; }
    public Guid? ObraId { get; init; }
    public string? ObraNome { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? PrecisaoMetros { get; init; }
    public DateTimeOffset? LocalizacaoObtidaEm { get; init; }
    public string? MotivoLocalizacao { get; init; }
    public DateTimeOffset? RecebidaEm { get; init; }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Serializar(DadosCapturaFoto dados) => JsonSerializer.Serialize(dados, Json);

    public static DadosCapturaFoto? Ler(string? json) => string.IsNullOrWhiteSpace(json)
        ? null : JsonSerializer.Deserialize<DadosCapturaFoto>(json, Json);

    // permitirArquivo: Ocorrências (18/11/2026) e Inspeções (09/12/2026) — a foto do acidente muitas vezes é tirada no celular de outra
    // pessoa e enviada depois. Ela entra com origem "arquivo", data/GPS lidos do próprio arquivo quando houver
    // (opcionais, nada comprovado) e o selo "Enviada de arquivo" na tela e no PDF.
    public static async Task<string> PrepararAsync(string? json, Guid registroId, Guid? obraId, IAppDbContext db, CancellationToken ct,
        bool permitirArquivo = false)
    {
        if (json?.Length > 8000) throw new InvalidOperationException("Os dados da foto excedem o limite permitido.");
        DadosCapturaFoto dados;
        try { dados = Ler(json) ?? new(); }
        catch (JsonException) { throw new InvalidOperationException("Os dados de captura da foto são inválidos."); }
        var deArquivo = permitirArquivo && dados.Origem == "arquivo";
        if (dados.Origem != "camera" && !deArquivo)
            throw new InvalidOperationException("Tire a foto pela câmera do sistema para registrar a evidência.");
        if (dados.RegistroId != registroId || obraId is null || dados.ObraId != obraId)
            throw new InvalidOperationException("A captura precisa pertencer a este registro e à sua obra. Abra a câmera neste registro.");
        if (deArquivo)
        {
            var temLat = dados.Latitude.HasValue;
            if (temLat != dados.Longitude.HasValue || (temLat && (dados.Latitude is < -90 or > 90 || dados.Longitude is < -180 or > 180)))
                throw new InvalidOperationException("A posição gravada na foto é inválida.");
            dados = dados with { PrecisaoMetros = null, LocalizacaoObtidaEm = temLat ? dados.CapturadaEm : null };
        }
        else if (!LocalizacaoValida(dados))
            throw new InvalidOperationException("A foto precisa de data, hora e geolocalização válidas no momento da captura. Confira a permissão de localização e refaça a foto.");
        if (dados.Local?.Length > 200) throw new InvalidOperationException("Informe o local da foto com até 200 caracteres.");
        var agora = DateTimeOffset.UtcNow;
        if (dados.CapturadaEm > agora.AddMinutes(5))
            throw new InvalidOperationException("A data da foto está no futuro. Confira o relógio do aparelho.");
        var obraNome = await db.Obras.Where(o => o.Id == obraId).Select(o => o.Nome).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(obraNome))
            throw new InvalidOperationException("Obra da captura não encontrada.");
        // Não preencher com o horário do envio: ele não é a data/hora da captura.
        dados = dados with { ObraId = obraId, ObraNome = obraNome, RecebidaEm = agora, Local = dados.Local?.Trim() };
        return JsonSerializer.Serialize(dados, Json);
    }

    public static IReadOnlyList<string> Pendencias(string? json)
    {
        var dados = Ler(json);
        var faltas = new List<string>();
        // Registros que já tinham fotos da galeria mantêm a regra histórica de encerramento.
        if (dados?.Origem == "arquivo")
        {
            if (dados.ObraId is null || string.IsNullOrWhiteSpace(dados.ObraNome)) faltas.Add("obra vinculada");
            return faltas;
        }
        if (dados?.CapturadaEm is null) faltas.Add("data e hora da captura");
        if (dados?.ObraId is null || string.IsNullOrWhiteSpace(dados.ObraNome)) faltas.Add("obra vinculada");
        if (!LocalizacaoValida(dados)) faltas.Add("geolocalização da captura");
        return faltas;
    }

    private static bool LocalizacaoValida(DadosCapturaFoto? d) =>
        d is { Latitude: >= -90 and <= 90, Longitude: >= -180 and <= 180, CapturadaEm: not null, LocalizacaoObtidaEm: not null }
        && (d.PrecisaoMetros is null || d.PrecisaoMetros is >= 0 and <= 100)
        && Math.Abs((d.CapturadaEm.Value - d.LocalizacaoObtidaEm.Value).TotalSeconds) <= 60;

    public static void ExigirCompleta(string? json, string rotulo)
    {
        var pendencias = Pendencias(json);
        if (pendencias.Count > 0)
            throw new InvalidOperationException($"{rotulo}: falta regularizar {string.Join(", ", pendencias)}. O registro permanece em andamento. Faça nova captura no local com os dados completos antes de finalizar.");
    }

    // Fotos existentes antes da adoção deste contrato não têm como recuperar a posição original.
    // As novas gravações passam pela validação de captura em PrepararAsync.
    public static void ExigirCompletaSeInformada(string? json, string rotulo)
    {
        if (!string.IsNullOrWhiteSpace(json)) ExigirCompleta(json, rotulo);
    }
}
