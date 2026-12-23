using System.Security.Cryptography;
using AAHBRANT.SST.Application.Acidentes.RelatoIa;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.ExigenciasCliente;

public record InfracaoCliente(string Codigo, NivelDesvioCliente? Nivel, string Descricao, string TextoCompleto);

// Tabela 2 do anexo de penalidades da InterCement (BR-ST-MA-001, versão 1, 12/2026): título curto e texto do anexo.
// NT-01 não tem nível fixo: é o Comitê da InterCement que enquadra.
public static class CatalogoInfracoesCliente
{
    public static readonly IReadOnlyList<InfracaoCliente> Itens =
    [
        new("GV-01", NivelDesvioCliente.Gravissima, "Álcool ou drogas, ou bafômetro acima de zero",
            "Consumir ou estar sob efeito de álcool ou drogas, ou resultado acima de zero no teste de bafômetro, no acesso ou na frente de trabalho."),
        new("GV-02", NivelDesvioCliente.Gravissima, "Permanecer sob carga suspensa ou içar sem permissão/plano de rigging",
            "Permanecer sob carga suspensa, ou executar içamento sem permissão ou sem plano de rigging quando exigido."),
        new("GV-03", NivelDesvioCliente.Gravissima, "Trabalho acima de 2 m sem proteção contra queda",
            "Trabalhar acima de 2 m sem proteção contra queda ou sem cinto paraquedista com duplo talabarte ancorado."),
        new("GV-04", NivelDesvioCliente.Gravissima, "Atividade sem análise de risco, PFACS ou permissão",
            "Executar atividade sem a análise de risco exigida (ART ou APT), atividade crítica sem PFACS ou sem permissão (PTE/PET), ou em desacordo com a permissão emitida, inclusive trabalho a quente sem PTE ou sem extintor no local."),
        new("GV-05", NivelDesvioCliente.Gravissima, "Intervir em equipamento sem bloqueio de energias",
            "Intervir em máquina, equipamento ou instalação sem bloqueio e etiquetagem de energias perigosas (Energia Zero) ou com bloqueio incompleto."),
        new("GV-06", NivelDesvioCliente.Gravissima, "Operar máquina com proteção de partes móveis removida",
            "Operar ou intervir em máquina ou correia transportadora com proteção de partes móveis removida, danificada ou ausente."),
        new("GV-07", NivelDesvioCliente.Gravissima, "Operar equipamento móvel sem habilitação ou autorização",
            "Operar equipamento móvel ou de guindar (ponte rolante, empilhadeira, guindaste, munck, pá carregadeira etc.) sem habilitação ou autorização registrada no crachá."),
        new("GV-08", NivelDesvioCliente.Gravissima, "Desativar sistema de segurança sem autorização",
            "Desativar, inibir ou contornar sistema ou dispositivo de segurança (intertravamento, sensor, alarme, chave de emergência) sem autorização formal."),
        new("GV-09", NivelDesvioCliente.Gravissima, "Espaço confinado sem PET, medição, ventilação ou vigia",
            "Entrar ou trabalhar em espaço confinado sem PET, sem medição de gases, sem ventilação mecânica ou sem vigia."),
        new("GV-10", NivelDesvioCliente.Gravissima, "Acessar a torre de ciclones sem PTE ou autorização",
            "Acessar a torre de ciclones sem PTE ou sem autorização da área."),
        new("GV-11", NivelDesvioCliente.Gravissima, "Descumprir Princípio ou Regra de Ouro em outra situação",
            "Descumprir o Princípio de Ouro ou qualquer Regra de Ouro em situação não listada nos outros códigos."),
        new("GV-12", NivelDesvioCliente.Gravissima, "Ocultar ou não comunicar acidente, incidente ou quase-acidente",
            "Ocultar ou deixar de comunicar imediatamente à InterCement Brasil acidente, incidente, quase acidente ou acidente ambiental."),
        new("GR-01", NivelDesvioCliente.Grave, "Empregado em atividade crítica sem treinamento de NR válido",
            "Alocar empregado em atividade crítica sem o treinamento de NR obrigatório válido (NR-10, 11, 12, 33, 35 e outras aplicáveis)."),
        new("GR-02", NivelDesvioCliente.Grave, "Andaime sem projetista no local ou ancoragem sem projeto e ART",
            "Montar ou usar andaime sem projetista no local, ou usar linha de vida ou ponto de ancoragem sem projeto e ART."),
        new("GR-03", NivelDesvioCliente.Grave, "Ferramenta elétrica sem liberação, sem cor do mês ou fora do padrão",
            "Usar ferramenta elétrica sem inspeção e liberação da Manutenção Elétrica ICB, sem fita da cor do mês, com tomada de 2 pinos, ou esmerilhadeira acima de 4½ polegadas sem liberação."),
        new("GR-04", NivelDesvioCliente.Grave, "Equipe que desconhece o PFACS ou os riscos da atividade",
            "Equipe que desconhece o PFACS ou os riscos da atividade em execução, constatado em campo."),
        new("GR-05", NivelDesvioCliente.Grave, "Impedir o direito de recusa",
            "Impedir ou não respeitar o direito de recusa do empregado."),
        new("GR-06", NivelDesvioCliente.Grave, "Subcontratar sem autorização ou empresa não homologada",
            "Subcontratar sem autorização expressa da Unidade ou com subcontratada não homologada."),
        new("GR-07", NivelDesvioCliente.Grave, "Retirar extintor fixo, fogo aberto ou isqueiro em trabalho a quente",
            "Retirar extintor de ponto fixo para uso em frente de trabalho, fazer fogo aberto ou usar isqueiro a gás em trabalho a quente."),
        new("GR-08", NivelDesvioCliente.Grave, "Descarte de resíduo ou produto químico sem controle",
            "Descartar resíduo perigoso, efluente ou produto químico sem controle ou em local não autorizado."),
        new("MD-01", NivelDesvioCliente.Media, "Sem EPI, EPI inadequado ou sem CA válido",
            "Empregado sem EPI, com EPI inadequado ao risco ou sem CA válido."),
        new("MD-02", NivelDesvioCliente.Media, "Área sem isolamento e sinalização",
            "Área de trabalho sem isolamento com cerquite e sinalização, ou trabalho sobreposto em desnível sem proteção."),
        new("MD-03", NivelDesvioCliente.Media, "Desrespeitar sinalização de segurança",
            "Desrespeitar sinalização de segurança existente na área."),
        new("MD-04", NivelDesvioCliente.Media, "Jornada acima dos limites",
            "Jornada acima dos limites: mais de 2 horas extras por dia, menos de 11 horas de descanso ou mais de 6 dias seguidos."),
        new("MD-05", NivelDesvioCliente.Media, "CAT fora do prazo ou cópia não enviada",
            "Não emitir a CAT em até 1 dia útil ou não enviar a cópia à ST local."),
        new("MD-06", NivelDesvioCliente.Media, "DDS não realizado ou lista não entregue",
            "Não realizar o DDS diário ou não entregar a lista de presença à ST."),
        new("MD-07", NivelDesvioCliente.Media, "Produto químico sem FDS, rótulo ou inventário",
            "Produto químico sem FDS, sem rotulagem GHS ou fora do inventário apresentado à ST."),
        new("MD-08", NivelDesvioCliente.Media, "Item crítico de alojamento não tratado em 24 h",
            "Requisito crítico de alojamento não tratado em até 24 horas."),
        new("MD-09", NivelDesvioCliente.Media, "Uso de EPI ou uniforme da InterCement",
            "Uso de EPI ou uniforme da InterCement Brasil (além do débito do valor previsto no Manual)."),
        new("MD-10", NivelDesvioCliente.Media, "Ferramenta manual improvisada ou fora do padrão",
            "Ferramenta manual improvisada ou fora do padrão (marreta ou martelo com cabo de madeira, talhadeira sem empunhadura de proteção)."),
        new("LV-01", NivelDesvioCliente.Leve, "Falta de ordem e limpeza ou circulação obstruída",
            "Falta de ordem e limpeza, ou área de circulação ou equipamento de emergência obstruído."),
        new("LV-02", NivelDesvioCliente.Leve, "Empregado sem crachá visível",
            "Empregado sem crachá em local visível."),
        new("LV-03", NivelDesvioCliente.Leve, "EPI fora do padrão sem exposição imediata",
            "EPI fora do padrão do Manual sem exposição imediata ao risco (ex.: modelo ou acessório divergente)."),
        new("LV-04", NivelDesvioCliente.Leve, "Filmar ou fotografar sem autorização",
            "Filmar ou fotografar nas dependências sem autorização prévia."),
        new("LV-05", NivelDesvioCliente.Leve, "Não registrar RCD ou faltar a reunião convocada",
            "Não registrar desvios no RCD ou faltar a reuniões de SST, comitês e CIPA para as quais foi convocada."),
        new("NT-01", null, "Não tipificado (nível definido pelo Comitê)",
            "Outro ato ou condição que gere risco e não esteja listado. O Comitê enquadra pelo potencial de gravidade."),
    ];

    public static InfracaoCliente? Obter(string? codigo) => Itens.FirstOrDefault(i => i.Codigo == codigo);
}

public static class RegrasDesvioCliente
{
    public const int JanelaReincidenciaDias = 90;
    public const int DiasUteisDefesa = 5;
    public const string CodigoOcultacao = "GV-12";

    // Segunda a sexta. O sistema não tem calendário de feriados (mesma limitação da CAT).
    public static DateTime PrazoDefesa(DateTime notificacao)
    {
        var dia = notificacao.Date;
        for (var i = 0; i < DiasUteisDefesa; i++) dia = CalendarioObra.ProximoDiaUtil(dia);
        return dia;
    }

    // Item 4.5: as três condições são cumulativas; aqui, com comprovação no registro.
    public static List<string> PendenciasIsencao(string codigo, string? medidaImediata, DateTime? comunicacao, bool temEvidencia)
    {
        // O item 4.5 não admite isenção quando há ocultação.
        if (codigo == CodigoOcultacao) return ["ocultação de acidente não tem isenção (item 4.5)"];
        var p = new List<string>();
        if (string.IsNullOrWhiteSpace(medidaImediata)) p.Add("medida de correção");
        if (comunicacao is null) p.Add("data da comunicação à InterCement");
        if (!temEvidencia) p.Add("evidência anexada");
        return p;
    }

    // Tabela 1. Leve na 1ª vez é advertência (0 SM) e, da 2ª reincidência em diante, passa a Média (2 SM).
    public static int SalariosMinimos(NivelDesvioCliente nivel, int reincidencia) => nivel switch
    {
        NivelDesvioCliente.Leve => reincidencia switch { 0 => 0, 1 => 1, _ => 2 },
        NivelDesvioCliente.Media => reincidencia == 0 ? 1 : 2,
        NivelDesvioCliente.Grave => reincidencia == 0 ? 2 : 4,
        _ => reincidencia == 0 ? 3 : 6,
    };

    // Tabela 3, além da multa.
    public static string Consequencia(NivelDesvioCliente nivel, int reincidencia) => (nivel, Math.Min(reincidencia, 2)) switch
    {
        (NivelDesvioCliente.Leve, 0) => "Advertência escrita e correção imediata",
        (NivelDesvioCliente.Leve, 1) => "Multa",
        (NivelDesvioCliente.Leve, _) => "Multa em dobro; passa a ser tratada como Média",
        (NivelDesvioCliente.Media, 0) => "Multa e plano de ação em até 10 dias",
        (NivelDesvioCliente.Media, 1) => "Multa em dobro e reunião com a liderança",
        (NivelDesvioCliente.Media, _) => "Multa em dobro e suspensão da frente",
        (NivelDesvioCliente.Grave, 0) => "Multa, paralisação da frente e substituição do empregado",
        (NivelDesvioCliente.Grave, 1) => "Multa em dobro e reciclagem da equipe",
        (NivelDesvioCliente.Grave, _) => "Multa em dobro, suspensão do contrato por até 30 dias e avaliação de rescisão",
        (_, 0) => "Multa, paralisação imediata e retirada do empregado",
        (_, 1) => "Multa em dobro, suspensão do contrato por até 30 dias e avaliação de rescisão",
        _ => "Rescisão motivada e bloqueio no cadastro de fornecedores",
    };

    // Item 7: ocultação de acidente, ou a 2ª Gravíssima (qualquer código) da obra em 12 meses.
    public static HashSet<Guid> ComBloqueioCadastral(IEnumerable<(Guid Id, string Codigo, NivelDesvioCliente Nivel, DateTime Data, bool Conta)> desvios)
    {
        var saida = new HashSet<Guid>();
        DateTime? anterior = null;
        foreach (var d in desvios.Where(x => x.Conta && x.Nivel == NivelDesvioCliente.Gravissima).OrderBy(x => x.Data).ThenBy(x => x.Id))
        {
            if (d.Codigo == CodigoOcultacao || (anterior is { } a && d.Data.Date <= a.Date.AddMonths(12))) saida.Add(d.Id);
            anterior = d.Data;
        }
        return saida;
    }

    // Quantas vezes seguidas o mesmo código se repetiu com até 90 dias entre uma e outra. Autodeclaração e
    // penalidade cancelada não contam.
    public static Dictionary<Guid, int> Reincidencias(IEnumerable<(Guid Id, string Codigo, DateTime Data, bool Conta)> desvios)
    {
        var saida = new Dictionary<Guid, int>();
        foreach (var grupo in desvios.GroupBy(d => d.Codigo))
        {
            DateTime? anterior = null;
            var nivel = 0;
            foreach (var d in grupo.OrderBy(x => x.Data).ThenBy(x => x.Id))
            {
                if (!d.Conta) { saida[d.Id] = 0; continue; }
                nivel = anterior is { } a && (d.Data.Date - a.Date).Days <= JanelaReincidenciaDias ? nivel + 1 : 0;
                anterior = d.Data;
                saida[d.Id] = nivel;
            }
        }
        return saida;
    }
}

public class CompetenciaExigenciaDto
{
    public int Ano { get; set; }
    public int Mes { get; set; }
    public DateTime Abertura { get; set; }
    public DateTime Prazo { get; set; }
    public SituacaoBancoDoc Situacao { get; set; } = SituacaoBancoDoc.NaoEnviado;
    public DateTime? DataEnvio { get; set; }
    public string? MotivoReprovacao { get; set; }
    public string? Observacoes { get; set; }
    public int DiasAtraso { get; set; }
    public int MesesSeguidosEmAtraso { get; set; }
    // % do valor mensal do contrato (0,5% por dia, limitado a 10%).
    public decimal MultaPercentual { get; set; }
    public string? Consequencia { get; set; }
    // O envio é "entre os dias 05 e 25": antes disso não bloqueia o registro, mas a tela avisa.
    public bool EnviadoAntesDaAbertura { get; set; }
    public bool Pendente => Situacao is SituacaoBancoDoc.NaoEnviado or SituacaoBancoDoc.Reprovado;
}

// Item 4.4 do anexo de penalidades.
public static class CompetenciasExigencia
{
    public const int DiaAbertura = 5;
    public const int DiaPrazo = 25;

    public static List<CompetenciaExigenciaDto> Montar(DateTime desde, DateTime? termino, DateTime hoje,
        IEnumerable<CompetenciaExigenciaCliente> gravadas)
    {
        var porMes = gravadas.ToDictionary(c => (c.Ano, c.Mes));
        var mes = new DateTime(desde.Year, desde.Month, 1);
        // Ligou depois do dia 25: o prazo deste mês já tinha passado, começa no próximo.
        if (desde.Day > DiaPrazo) mes = mes.AddMonths(1);
        var ultimo = termino is { } t && t < hoje ? t : hoje;
        var lista = new List<CompetenciaExigenciaDto>();
        var seguidos = 0;
        for (; mes <= ultimo.Date; mes = mes.AddMonths(1))
        {
            porMes.TryGetValue((mes.Year, mes.Month), out var g);
            var dto = new CompetenciaExigenciaDto
            {
                Ano = mes.Year, Mes = mes.Month,
                Abertura = new DateTime(mes.Year, mes.Month, DiaAbertura),
                Prazo = new DateTime(mes.Year, mes.Month, DiaPrazo),
                Situacao = g?.Situacao ?? SituacaoBancoDoc.NaoEnviado,
                DataEnvio = g?.DataEnvio, MotivoReprovacao = g?.MotivoReprovacao, Observacoes = g?.Observacoes,
            };
            // Reprovado conta como não entregue: o anexo pune também envio incompleto ou irregular.
            var fim = dto.Pendente ? hoje.Date : (dto.DataEnvio ?? dto.Prazo).Date;
            dto.DiasAtraso = Math.Max(0, (fim - dto.Prazo).Days);
            seguidos = dto.DiasAtraso > 0 ? seguidos + 1 : 0;
            dto.MesesSeguidosEmAtraso = seguidos;
            dto.MultaPercentual = Math.Min(10m, dto.DiasAtraso * 0.5m);
            dto.Consequencia = seguidos switch
            {
                0 => null,
                1 => "Multa por dia de atraso",
                2 => "Multa e retenção de 30% das notas pendentes",
                3 => "Multa e retenção integral das notas pendentes",
                _ => "Multa, retenção integral e possível rescisão do contrato",
            };
            dto.EnviadoAntesDaAbertura = !dto.Pendente && dto.DataEnvio < dto.Abertura;
            lista.Add(dto);
        }
        return lista;
    }

    // O mês não enviado não tem linha no banco, mas o motor de alertas precisa de um id estável.
    public static Guid IdAlerta(Guid obraId, int ano, int mes)
    {
        var b = new byte[24];
        obraId.TryWriteBytes(b);
        BitConverter.TryWriteBytes(b.AsSpan(16), ano);
        BitConverter.TryWriteBytes(b.AsSpan(20), mes);
        return new Guid(MD5.HashData(b));
    }
}
