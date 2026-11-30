namespace AAHBRANT.SST.Application.Cameras;

// Teto diário de consumo da IA por câmera (seção Cameras:TetoDiario do appsettings). Sem a seção configurada valem os padrões.
// O dia é o de Brasília (UTC-3): o contador volta a zero às 00:00 de Brasília, 03:00 UTC.
public class TetoDiarioCameraOpcoes
{
    public const string Secao = "Cameras:TetoDiario";

    // Análises por câmera por dia quando a câmera não tem teto próprio (Camera.TetoAnalisesDia). 0 = sem teto.
    public int AnalisesPorCamera { get; set; } = 2000;

    // Tokens (entrada + saída) por câmera por dia. 0 = sem teto.
    public long TokensPorCamera { get; set; }
}
