using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Documentos;

namespace AAHBRANT.SST.Infrastructure.Tests.Documentos;

public class DireitoRecusaPdfServiceTests
{
    static DireitoRecusaPdfServiceTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

    // Dados fictícios. Com RECUSA_PDF_SAIDA definido (pasta), grava os arquivos para conferência visual.
    [Fact]
    public void Gerar_CompletoVazioLongoEPlaca()
    {
        var r = new DireitoRecusaDto
        {
            Numero = "DR-2026-0001", ObraNome = "Caxitu", Data = new(2026, 12, 30), Empresa = "AAHBRANT", GestorImediato = "Pessoa Exemplo A", NomeIdentificou = "Pessoa Exemplo B",
            PessoasEnvolvidas = 4, Local = "Vala de drenagem, trecho 2", OrigemAtividade = OrigemDireitoRecusa.Engenharia, Descricao = "Vala com mais de 1,20 m sem escoramento e com material na borda. Texto de exemplo.",
            Riscos = RiscoDireitoRecusa.QuedaAltura | RiscoDireitoRecusa.Outro, OutroRisco = "Soterramento", Situacao = SituacaoDireitoRecusa.Encerrado,
            RiscoProcede = true, PossivelControlar = true, RecomendacoesGestao = "Escorar a vala e afastar o material da borda.", AvaliadorGestao = "Pessoa Exemplo A", DataAvaliacaoGestao = new(2026, 12, 30),
            AcaoAdequada = true, ComentariosSst = "Conferir o escoramento antes da retomada.", AvaliadorSst = "Pessoa Exemplo C", DataAvaliacaoSst = new(2026, 12, 30),
            RiscoEliminado = true, AindaExisteRisco = false, ResponsavelEncerramento = "Pessoa Exemplo A", DataEncerramento = new(2026, 12, 31),
        };
        var s = new DireitoRecusaPdfService();
        var saida = Environment.GetEnvironmentVariable("RECUSA_PDF_SAIDA");
        void Conferir(string nome, byte[] pdf)
        {
            Assert.Equal("%PDF"u8.ToArray(), pdf[..4]);
            if (saida is { Length: > 0 }) File.WriteAllBytes(Path.Combine(saida, nome), pdf);
        }
        Conferir("formulario.pdf", s.Formulario(r, false));
        Conferir("divulgacao.pdf", s.Formulario(r, true));
        Conferir("placa.pdf", s.Placa(r));
        Conferir("vazio.pdf", s.Formulario(new() { Riscos = RiscoDireitoRecusa.OrganizacaoLimpeza }, false));
        var longo = string.Concat(Enumerable.Repeat("Texto longo de exemplo. ", 62));
        r.Descricao = r.RecomendacoesGestao = r.ComentariosSst = longo;
        r.Local = r.Empresa = new string('W', 200);
        r.OutroRisco = string.Concat(Enumerable.Repeat("outro risco ", 10));
        Conferir("longo.pdf", s.Formulario(r, false));
        Conferir("placa-longa.pdf", s.Placa(r));
    }
}
