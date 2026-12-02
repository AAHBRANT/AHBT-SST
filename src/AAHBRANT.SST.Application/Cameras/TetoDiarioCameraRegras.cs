using FluentValidation;

namespace AAHBRANT.SST.Application.Cameras;

// Regras do teto diário compartilhadas entre o analisador e a consulta da lista de câmeras.
public static class TetoDiarioCameraRegras
{
    public const int TetoAnalisesMinimo = 1;
    public const int TetoAnalisesMaximo = 100_000;
    public const string MensagemTetoForaDaFaixa = "O teto de análises por dia precisa estar entre 1 e 100.000.";

    // Teto próprio da câmera: nulo (usa o global) ou 1 a 100.000.
    public static IRuleBuilderOptions<T, int?> TetoDeAnalises<T>(this IRuleBuilder<T, int?> regra)
        => regra.Must(t => t is null or >= TetoAnalisesMinimo and <= TetoAnalisesMaximo).WithMessage(MensagemTetoForaDaFaixa);

    // Data de hoje em Brasília (UTC-3, sem horário de verão) para o instante UTC informado.
    public static DateTime DiaEmBrasilia(DateTime agoraUtc) => agoraUtc.AddHours(-3).Date;

    // Teto de análises que vale para a câmera: o próprio ou, sem ele, o global. 0 = sem teto.
    public static int AnalisesEfetivas(int? tetoDaCamera, TetoDiarioCameraOpcoes opcoes)
        => tetoDaCamera ?? Math.Max(0, opcoes.AnalisesPorCamera);

    // Os contadores do dia só valem se forem do dia de hoje em Brasília.
    public static bool ContadoresSaoDeHoje(DateTime? diaDoConsumo, DateTime agoraUtc) => diaDoConsumo == DiaEmBrasilia(agoraUtc);

    // Teto atingido com os contadores informados (já considerados do dia de hoje).
    public static bool Atingido(int analisesNoDia, long tokensNoDia, int tetoAnalises, TetoDiarioCameraOpcoes opcoes)
        => (tetoAnalises > 0 && analisesNoDia >= tetoAnalises)
           || (opcoes.TokensPorCamera > 0 && tokensNoDia >= opcoes.TokensPorCamera);
}
