using System.Globalization;
using System.Text;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public record ResultadoObrasGNesisSync(int Lidas, int Novas, int Pendentes, int NaoEhObraAutomatica, int JaVinculadas, int Atualizadas);

// Lista os centros de custo do G-NESIS e registra cada código uma única vez em ObrasGNesis.
// Idempotente. Nunca sobrescreve decisão humana. Log só com códigos (sem chave, sem endereço).
public class GNesisObrasSyncService(IGNesisClient client, SstDbContext db, ILogger<GNesisObrasSyncService> log)
{
    public static string NormalizarCodigo(string? codigo) => (codigo ?? "").Trim().ToUpperInvariant();

    // "parece teste": nome com "teste", sem considerar acento nem caixa.
    public static bool PareceTeste(params string?[] nomes) =>
        nomes.Any(n => SemAcento(n).Contains("teste", StringComparison.Ordinal));

    private static string SemAcento(string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return "";
        var sb = new StringBuilder();
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    public async Task<ResultadoObrasGNesisSync> SincronizarAsync(CancellationToken ct)
    {
        var lidas = (await client.ListarObrasAsync(ct))
            .Where(o => NormalizarCodigo(o.Codigo).Length is > 0 and <= 100)
            .GroupBy(o => NormalizarCodigo(o.Codigo)).Select(g => (Codigo: g.Key, Obra: g.Last())).ToList();

        var existentes = await db.Set<ObraGNesis>().ToDictionaryAsync(o => o.CodigoExterno, ct);
        var vinculos = await db.Set<GsupriObra>().Select(v => new { v.CodigoExterno, v.ObraId }).ToDictionaryAsync(v => v.CodigoExterno, v => v.ObraId, ct);
        var agora = DateTime.UtcNow;
        int novas = 0, pendentes = 0, automaticas = 0, vinculadas = 0, atualizadas = 0;
        var codigosNovos = new List<string>();
        var codigosArquivados = new List<string>();

        foreach (var (codigo, o) in lidas)
        {
            var arquivada = string.Equals(o.Status?.Trim(), "ARQUIVADO", StringComparison.OrdinalIgnoreCase);
            if (!existentes.TryGetValue(codigo, out var registro))
            {
                registro = new ObraGNesis { CodigoExterno = codigo };
                CopiarDescricao(registro, o);
                if (vinculos.TryGetValue(codigo, out var obraId))
                    Decidir(registro, DecisaoObraGNesis.Ativada, true, agora, obraId);
                else if (arquivada || PareceTeste(o.Nome, o.NomeCompleto))
                    Decidir(registro, DecisaoObraGNesis.NaoEhObra, true, agora);
                db.Add(registro);
                existentes[codigo] = registro;
                novas++;
                switch (registro.Decisao)
                {
                    case DecisaoObraGNesis.Ativada: vinculadas++; break;
                    case DecisaoObraGNesis.NaoEhObra: automaticas++; break;
                    default: pendentes++; codigosNovos.Add(codigo); break;
                }
                continue;
            }
            // Decisão já tomada (humana ou automática): não mexe na decisão nem na descrição.
            // Só o status acompanha o G-NESIS, para avisar quando uma obra ativada for arquivada lá (nada é desligado sozinho).
            if (registro.Decisao != DecisaoObraGNesis.Pendente)
            {
                var statusNovo = Aparar(o.Status, 30)?.ToUpperInvariant() ?? "";
                if (statusNovo != registro.StatusGNesis)
                {
                    if (registro.Decisao == DecisaoObraGNesis.Ativada && statusNovo == "ARQUIVADO") codigosArquivados.Add(codigo);
                    registro.StatusGNesis = statusNovo;
                    atualizadas++;
                }
                continue;
            }
            if (vinculos.TryGetValue(codigo, out var vinculoObraId))
            {
                // Vinculada à mão na aba do G-SUPRI depois que apareceu aqui: reconhece, sem alerta.
                CopiarDescricao(registro, o);
                Decidir(registro, DecisaoObraGNesis.Ativada, true, agora, vinculoObraId);
                vinculadas++; atualizadas++;
                continue;
            }
            var antes = (registro.Nome, registro.NomeCompleto, registro.StatusGNesis, registro.Cep, registro.Endereco, registro.Cidade, registro.Uf);
            CopiarDescricao(registro, o);
            if (antes != (registro.Nome, registro.NomeCompleto, registro.StatusGNesis, registro.Cep, registro.Endereco, registro.Cidade, registro.Uf)) atualizadas++;
        }

        await db.SaveChangesAsync(ct);
        log.LogInformation("G-NESIS obras: {Lidas} lida(s), {Novas} nova(s) ({Pendentes} aguardando decisão, {Auto} marcada(s) como não é obra, {Vinc} já vinculada(s)), {Atualizadas} atualizada(s).",
            lidas.Count, novas, pendentes, automaticas, vinculadas, atualizadas);
        if (codigosNovos.Count > 0)
            log.LogInformation("G-NESIS obras aguardando decisão (códigos): {Codigos}.", string.Join(", ", codigosNovos));
        if (codigosArquivados.Count > 0)
            log.LogWarning("G-NESIS obras ativadas que passaram a ARQUIVADO no G-NESIS (códigos): {Codigos}.", string.Join(", ", codigosArquivados));
        return new ResultadoObrasGNesisSync(lidas.Count, novas, pendentes, automaticas, vinculadas, atualizadas);
    }

    private static void Decidir(ObraGNesis r, DecisaoObraGNesis decisao, bool automatica, DateTime agora, Guid? obraId = null)
    {
        r.Decisao = decisao; r.DecisaoAutomatica = automatica; r.ObraId = obraId; r.DecididaEmUtc = agora;
    }

    private static string? Aparar(string? s, int max)
    {
        s = s?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        return s.Length > max ? s[..max] : s;
    }

    public static string? MontarEndereco(EnderecoGNesis? e)
    {
        if (e is null) return null;
        var rua = string.Join(", ", new[] { e.Logradouro, e.Numero }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));
        var partes = new[] { rua, e.Complemento?.Trim(), e.Bairro?.Trim() }.Where(x => !string.IsNullOrWhiteSpace(x));
        var texto = string.Join(" - ", partes);
        return texto.Length == 0 ? null : texto;
    }

    private static void CopiarDescricao(ObraGNesis r, CentroCustoGNesis o)
    {
        r.Nome = Aparar(o.Nome, 200) ?? Aparar(o.NomeCompleto, 200) ?? r.CodigoExterno;
        r.NomeCompleto = Aparar(o.NomeCompleto, 300);
        r.StatusGNesis = Aparar(o.Status, 30)?.ToUpperInvariant() ?? "";
        r.Cep = Aparar(o.Endereco?.Cep, 10);
        r.Endereco = Aparar(MontarEndereco(o.Endereco), 300);
        r.Cidade = Aparar(o.Endereco?.Cidade, 100);
        r.Uf = Aparar(o.Endereco?.Uf, 2)?.ToUpperInvariant();
    }
}
