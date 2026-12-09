using AAHBRANT.SST.Application.Acidentes.RelatoIa;
using AAHBRANT.SST.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Acidentes;

// Prazo da CAT (Comunicação de Acidente de Trabalho), 09/12/2026 — mockup docs/mockups/prazo-cat-2026-12-09.html.
//
// Regra usada (Lei 8.213/91, art. 22 — VALIDAR com jurídico/SESMT): até o 1º dia útil seguinte ao acidente;
// em caso de óbito, imediatamente (prazo = o próprio dia do acidente). Dia útil = segunda a sexta; feriados
// não são considerados (o sistema não tem calendário de feriados — mesma limitação do CalendarioObra).
//
// Exige CAT: ocorrência do tipo Acidente ou Doença ocupacional com pelo menos um funcionário envolvido.
// Quase-acidente, registro de ocorrência, ocorrência só com pessoa externa etc.: "Não se aplica".
public static class PrazoCatAcidente
{
    // Alerta e trava de encerramento só para ocorrências registradas a partir da entrada desta regra
    // (meia-noite de Brasília de 09/12/2026): evita bloquear/alertar ocorrências antigas em andamento.
    public static readonly DateTime ControladoApartirDeUtc = new(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc);

    public static bool ExigeCat(TipoOcorrencia tipo, bool temFuncionarioEnvolvido)
        => temFuncionarioEnvolvido && tipo is TipoOcorrencia.Acidente or TipoOcorrencia.DoencaOcupacional;

    // Último dia (data de Brasília) para emitir a CAT.
    public static DateTime PrazoFinal(DateTime dataAcidente, GravidadeAcidente gravidade)
        => gravidade == GravidadeAcidente.Obito ? dataAcidente.Date : CalendarioObra.ProximoDiaUtil(dataAcidente);

    public static bool Controlado(DateTime createdAtUtc) => createdAtUtc >= ControladoApartirDeUtc;

    public static SituacaoCat Situacao(
        bool exige, DateTime dataAcidente, GravidadeAcidente gravidade, string? numeroCat, DateTime? dataEmissaoCat, DateTime hojeBrasilia)
    {
        if (!exige) return SituacaoCat.NaoSeAplica;
        var prazo = PrazoFinal(dataAcidente, gravidade);
        if (!string.IsNullOrWhiteSpace(numeroCat))
        {
            if (dataEmissaoCat is null) return SituacaoCat.Emitida;
            return dataEmissaoCat.Value.Date <= prazo ? SituacaoCat.EmitidaNoPrazo : SituacaoCat.EmitidaForaDoPrazo;
        }
        return hojeBrasilia.Date <= prazo ? SituacaoCat.AguardandoEmissao : SituacaoCat.PrazoEncerrado;
    }

    // Completa os campos da CAT nos DTOs (lista e detalhe). Chamar depois de Envolvidos preenchido.
    public static async Task PreencherAsync(IAppDbContext db, IReadOnlyList<AcidenteDto> acidentes, CancellationToken ct)
    {
        if (acidentes.Count == 0) return;
        var ids = acidentes.Select(a => a.Id).ToList();
        var dados = await db.Acidentes.Where(a => ids.Contains(a.Id))
            .Select(a => new { a.Id, a.CreatedAtUtc, a.DataEmissaoCat, a.TipoCat, a.MotivoAtrasoCat, a.CatRegistradaPorUsuarioId })
            .ToDictionaryAsync(a => a.Id, ct);
        var usuarioIds = dados.Values.Where(d => d.CatRegistradaPorUsuarioId.HasValue).Select(d => d.CatRegistradaPorUsuarioId!.Value).Distinct().ToList();
        var nomes = usuarioIds.Count == 0 ? new Dictionary<Guid, string>()
            : await db.Usuarios.IgnoreQueryFilters().Where(u => usuarioIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
        var comComprovante = await db.AcidentesCatComprovantes.Where(c => ids.Contains(c.AcidenteId))
            .Select(c => c.AcidenteId).Distinct().ToListAsync(ct);
        var hoje = CalendarioObra.AgoraEmBrasilia();

        foreach (var a in acidentes)
        {
            if (!dados.TryGetValue(a.Id, out var d)) continue;
            a.ExigeCat = ExigeCat(a.Tipo, a.Envolvidos.Count > 0 || a.TrabalhadorId.HasValue);
            a.PrazoCat = a.ExigeCat ? PrazoFinal(a.Data, a.Gravidade) : null;
            a.SituacaoCat = Situacao(a.ExigeCat, a.Data, a.Gravidade, a.NumeroCat, d.DataEmissaoCat, hoje);
            a.CatControlada = Controlado(d.CreatedAtUtc);
            a.DataEmissaoCat = d.DataEmissaoCat;
            a.TipoCat = d.TipoCat;
            a.MotivoAtrasoCat = d.MotivoAtrasoCat;
            a.CatRegistradaPorNome = d.CatRegistradaPorUsuarioId.HasValue ? nomes.GetValueOrDefault(d.CatRegistradaPorUsuarioId.Value) : null;
            a.TemComprovanteCat = comComprovante.Contains(a.Id);
        }
    }
}
