namespace AAHBRANT.SST.Application.Common.Interfaces;

// Abstração da leitura do ponto (batida de ENTRADA) no G-RH. Como ASO e Alojamento, a leitura é direta no banco
// do G-RH (tabelas `ponto_batidas` e `ponto_resumo_diario`, dados que vêm da Solides), só SELECT, filtrada por dia.
// Implementação real em Infrastructure (PontoGrhDbClient). Só a entrada interessa ao confronto com o DDS: saída,
// fotos, coordenadas e NSR NÃO são lidas. Dos afastamentos só o período é lido (nem o tipo, nem cid/médico).
public interface IPontoGrhClient
{
    // Entradas de um dia (data civil de Brasília). Lança exceção se o G-RH estiver sem configuração ou fora do ar;
    // quem chama trata a falha (o relatório sai com o aviso "confronto indisponível").
    Task<PontoDiaGrhResultado> ListarEntradasDoDiaAsync(DateOnly data, CancellationToken ct = default);
}

// PosicaoEmBrasilia = momento da última sincronização do ponto vista no G-RH ("ponto na posição de HH:mm").
// Nulo quando não há nenhuma batida sincronizada.
public record PontoDiaGrhResultado(
    IReadOnlyList<EntradaPontoGrhDto> Entradas,
    DateTime? PosicaoEmBrasilia);

// Cpf: somente dígitos (11). Quem consome calcula o CpfHash com ICpfHashService para achar o Trabalhador; o CPF
// em texto nunca é gravado, logado nem exibido. PrimeiraEntradaBrasilia: horário da 1ª entrada do dia já convertido
// de UTC para Brasília (nulo quando o dia não tem batida, apenas situação). EntradaEditada: a entrada foi editada
// manualmente no G-RH (sinalizada à parte).
public record EntradaPontoGrhDto(
    string Cpf,
    DateOnly Data,
    DateTime? PrimeiraEntradaBrasilia,
    bool EntradaEditada,
    SituacaoDiaPonto Situacao);

// Situação do dia do colaborador, derivada de ponto_resumo_diario (falta, feriado, minutos_previstos), ferias e
// afastamentos. Motivo de afastamento/atestado NUNCA é exposto nem lido: qualquer afastamento é só Afastado.
// AusenciaJustificada fica no enum por compatibilidade, mas não é mais produzida pelo PontoGrhDbClient.
public enum SituacaoDiaPonto
{
    Desconhecida = 0,
    Trabalhado = 1,
    Folga = 2,
    Feriado = 3,
    Ferias = 4,
    Afastado = 5,
    AusenciaJustificada = 6,
    Falta = 7
}
