using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Documentos;

namespace AAHBRANT.SST.Infrastructure.Tests.Documentos;

public class PfacsPdfServiceTests
{
    static PfacsPdfServiceTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

    // Dados fictícios. Com PFACS_PDF_SAIDA definido, grava o arquivo para conferência visual.
    [Fact]
    public void Gerar_CompletoEVazio()
    {
        var c = RegrasPfacs.Inicial();
        List<RiscoPfacs> Riscos(int n) => Enumerable.Range(1, n).Select(i => new RiscoPfacs { Perigo = $"Desmoronamento de talude ({i})", Medidas = "Escorar a vala conforme projeto\nManter material a distância segura da borda\nParar com chuva" }).ToList();
        c.AtividadesCriticas = ["ESCAVACAO", "ICAMENTO"];
        c.Participantes = [new() { Nome = "Pessoa Exemplo A", Empresa = "AAHBRANT" }, new() { Nome = "Pessoa Exemplo B", Empresa = "AAHBRANT" }];
        c.Escopo = "Escavação mecanizada de vala para drenagem, com içamento de tubos. Texto de exemplo.";
        c.Turnos = "Essa atividade será realizada em 1 turno, das 07:00 às 17:00.";
        c.RecursosHumanos = [new() { Cargo = "Operador de escavadeira", Quantidade = 1, Empresa = "AAHBRANT", Horario = "07:00 às 17:00" }, new() { Cargo = "Servente", Quantidade = 4, Empresa = "AAHBRANT", Horario = "07:00 às 17:00" }];
        c.Responsaveis = [new() { Nome = "Pessoa Exemplo B", Cargo = "Encarregado", Empresa = "AAHBRANT", Turno = "Diurno" }];
        c.Terceiros = [new() { Nome = "Empresa Exemplo de Içamento", Especialidade = "Içamento", Comprovacao = "Atestado técnico anexo" }];
        c.RiscosPremissas = Riscos(1);
        c.Etapas = [new() { Titulo = "Escavação da vala", Passos = "Isolar a área\nEscavar por trechos", Nota = "Em caso de chuva, parar e retirar todos.", Riscos = Riscos(3) }, new() { Titulo = "Içamento dos tubos", Passos = "Conferir acessórios\nIçar com cabo guia", Riscos = Riscos(4) }];
        c.FerramentasManuais = "Pá\nEnxada"; c.FerramentasEletricas = "Não se aplica"; c.EquipamentosEspeciais = "Escavadeira hidráulica\nCaminhão guindauto";
        c.EquipamentosResgate = "Maca\nEscada"; c.Epcs = "Tela de isolamento"; c.Epis = "Capacete\nBotina\nLuva";
        c.Normas = string.Join('\n', RegrasPfacs.NormasSugeridas(c.AtividadesCriticas));
        c.PlanoEmergencia = "SAMU – 192\nCorpo de Bombeiros – 193\nPonto de encontro: portaria.";
        c.Liderancas.ForEach(l => l.Nomes = "Pessoa Exemplo B");
        c.Elaborador = new() { Nome = "Pessoa Exemplo A", Cargo = "Técnico(a) de Segurança" };
        c.Executantes = Enumerable.Range(1, 5).Select(i => new ExecutantePfacs { Nome = $"Executante Exemplo {i}", AreaEmpresa = "Civil / AAHBRANT" }).ToList();
        PfacsDto Dto(ConteudoPfacs x, params PfacsAnexoDto[] anexos) => new()
        {
            Numero = "PFACS-2026-0001", ObraNome = "Caxitu", AtividadeNome = "Escavação de vala e içamento de tubos", Area = "Expedição", DataElaboracao = new(2026, 12, 30), DataVencimento = new(2027, 1, 30),
            Conteudo = x, Anexos = [.. anexos], Atividades = RegrasPfacs.Atividades.Select(a => new AtividadeCriticaPfacsDto(a.Codigo, a.Texto, x.AtividadesCriticas.Contains(a.Codigo))).ToList(),
        };

        var pdf = new PfacsPdfService().Gerar(Dto(c, new PfacsAnexoDto(Guid.NewGuid(), TipoAnexoPfacs.PlanoRigging, "plano-rigging.pdf")));
        Assert.Equal("%PDF"u8.ToArray(), pdf[..4]);
        var vazio = Dto(new());
        vazio.Pendencias = [new(1, "x")];
        Assert.NotEmpty(new PfacsPdfService().Gerar(vazio));
        if (Environment.GetEnvironmentVariable("PFACS_PDF_SAIDA") is { Length: > 0 } saida) File.WriteAllBytes(saida, pdf);
    }
}
