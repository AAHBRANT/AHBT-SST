using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Obras.Paralisacao;

public record ParalisacaoObraDto(
    Guid Id,
    Guid ObraId,
    DateTime DataInicio,
    DateTime? DataRetornoPrevista,
    bool RetomarAutomaticamente,
    DateTime? DataRetorno,
    MotivoParalisacaoObra Motivo,
    string MotivoDescricao,
    string? Observacao,
    StatusObra StatusAnterior,
    string Situacao,
    int DiasParalisados,
    string? RegistradaPorNome,
    DateTime RegistradaEmUtc,
    string? RetomadaPorNome,
    DateTime? RetomadaEmUtc,
    bool RetomadaAutomaticamente);

public record PeriodoParalisacaoDto(DateTime Inicio, DateTime? Retorno);

public static class ParalisacaoObraMapeamento
{
    public const string SituacaoAgendada = "Agendada";
    public const string SituacaoEmCurso = "EmCurso";
    public const string SituacaoEncerrada = "Encerrada";

    public static string DescricaoMotivo(MotivoParalisacaoObra motivo) => motivo switch
    {
        MotivoParalisacaoObra.RecessoFeriasColetivas => "Recesso/férias coletivas",
        MotivoParalisacaoObra.ChuvaClima => "Chuva/clima",
        MotivoParalisacaoObra.EmbargoInterdicao => "Embargo/interdição",
        MotivoParalisacaoObra.FaltaMaterial => "Falta de material",
        MotivoParalisacaoObra.DecisaoCliente => "Decisão do cliente",
        _ => "Outro"
    };

    public static string Situacao(ParalisacaoObra p, DateTime hoje)
    {
        if (p.DataRetorno is { } r && r.Date <= hoje.Date) return SituacaoEncerrada;
        return p.DataInicio.Date > hoje.Date ? SituacaoAgendada : SituacaoEmCurso;
    }

    // Dias parados até hoje (inclusive); agendada = 0.
    public static int DiasParalisados(ParalisacaoObra p, DateTime hoje)
    {
        var fim = p.DataRetorno is { } r ? r.Date.AddDays(-1) : hoje.Date;
        if (fim > hoje.Date) fim = hoje.Date;
        return fim < p.DataInicio.Date ? 0 : (int)(fim - p.DataInicio.Date).TotalDays + 1;
    }

    public static ParalisacaoObraDto ParaDto(ParalisacaoObra p, DateTime hoje) => new(
        p.Id, p.ObraId, p.DataInicio.Date, p.DataRetornoPrevista?.Date, p.RetomarAutomaticamente, p.DataRetorno?.Date,
        p.Motivo, DescricaoMotivo(p.Motivo), p.Observacao, p.StatusAnterior, Situacao(p, hoje), DiasParalisados(p, hoje),
        p.RegistradaPorNome, p.CreatedAtUtc, p.RetomadaPorNome, p.RetomadaEmUtc, p.RetomadaAutomaticamente);
}
