using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.EnviosDocumento;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.EnviosDocumento;

// Envio da ocorrência à equipe da obra (10/12/2026): destinatários são usuários do sistema (técnico, engenheiro,
// administrativo com perfil na obra), com e-mail e WhatsApp do próprio perfil. Não existe mais contato da obra.
public class EnvioOcorrenciaEquipeTests
{
    // ---------- WhatsApp ----------

    [Theory]
    [InlineData("(11) 98765-4321", "+5511987654321")]
    [InlineData("11987654321", "+5511987654321")]
    [InlineData("+55 21 99876-5432", "+5521998765432")]
    [InlineData("5531988887777", "+5531988887777")]
    [InlineData("011 98765-4321", "+5511987654321")]
    [InlineData("(61) 3333-4444", "+556133334444")]
    public void WhatsApp_Valido_NormalizaE164(string entrada, string esperado) =>
        Assert.Equal(esperado, TelefoneWhatsApp.Normalizar(entrada));

    [Theory]
    [InlineData("98765-4321")]          // sem DDD
    [InlineData("(10) 98765-4321")]     // DDD inexistente
    [InlineData("(11) 88765-4321")]     // 9 dígitos sem começar com 9
    [InlineData("(11) 9876-543")]       // curto
    [InlineData("+1 415 555 2671")]     // outro país
    [InlineData("abc11987654321")]
    [InlineData("")]
    public void WhatsApp_Invalido_RetornaNull(string entrada) =>
        Assert.Null(TelefoneWhatsApp.Normalizar(entrada));

    // ---------- Envio ----------

    private sealed class PdfFalso : IGeradorPdfOcorrencia
    {
        public Task<byte[]> GerarAsync(Guid acidenteId, CancellationToken ct) => Task.FromResult(new byte[] { 1, 2, 3 });
    }

    private sealed class EmailFalso : IEmailService
    {
        public List<(string Para, int Anexos)> Enviados { get; } = new();
        public string? FalharPara { get; init; }

        public Task EnviarAsync(string para, string assunto, string corpoHtml, CancellationToken ct = default) =>
            EnviarAsync(para, assunto, corpoHtml, Array.Empty<AnexoEmail>(), ct);

        public Task EnviarAsync(string para, string assunto, string corpoHtml, IReadOnlyList<AnexoEmail> anexos, CancellationToken ct = default)
        {
            if (para == FalharPara) throw new InvalidOperationException("caixa recusou");
            Enviados.Add((para, anexos.Count));
            return Task.CompletedTask;
        }
    }

    private static async Task<(IAppDbContext Db, Obra Obra, Acidente Acidente, Usuario Gestor, Usuario Eng)> CenarioAsync(
        StatusAcidente status = StatusAcidente.Concluido)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "OB-1", Nome = "Obra Teste" };
        db.Obras.Add(obra);
        var acidente = new Acidente { ObraId = obra.Id, Local = "Bloco A", Descricao = "Queda de material", Status = status, Data = new DateTime(2026, 12, 1) };
        db.Acidentes.Add(acidente);
        var gestor = EquipeDeTeste.Usuario(db, obra.Id, "Gestor", email: "gestor@exemplo.com");
        var eng = EquipeDeTeste.Usuario(db, obra.Id, "Eng", EquipeDeTeste.FuncaoEngenheiro, "+5511987654321", email: "eng@exemplo.com");
        await db.SaveChangesAsync();
        return (db, obra, acidente, gestor, eng);
    }

    private static EnviarOcorrenciaCommandHandler Handler(IAppDbContext db, EmailFalso email) =>
        new(db, new PdfFalso(), new ICanalEnvio[] { new CanalEnvioEmail(email), new CanalEnvioWhatsAppIndisponivel() });

    [Fact]
    public async Task Enviar_RegistraHistoricoPorDestinatarioECanal_WhatsAppIndisponivel()
    {
        var (db, obra, acidente, gestor, eng) = await CenarioAsync();
        var email = new EmailFalso();

        var resultado = await Handler(db, email).Handle(
            new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id, eng.Id }, "Segue", null, "Técnica Ana"), CancellationToken.None);

        Assert.Equal(3, resultado.Count); // gestor e-mail, engenheiro WhatsApp + e-mail
        Assert.Equal(new[] { "eng@exemplo.com", "gestor@exemplo.com" }, email.Enviados.Select(e => e.Para).OrderBy(x => x));
        Assert.All(email.Enviados, e => Assert.Equal(1, e.Anexos));

        var historico = await db.EnviosDocumento.ToListAsync();
        Assert.Equal(3, historico.Count);
        Assert.All(historico, e =>
        {
            Assert.Equal(TipoDocumentoEnvio.Ocorrencia, e.TipoDocumento);
            Assert.Equal(acidente.Id, e.DocumentoId);
            Assert.Equal(obra.Id, e.ObraId);
            Assert.Equal("Técnica Ana", e.EnviadoPorNome);
            Assert.NotNull(e.UsuarioDestinoId);
        });
        Assert.Equal(2, historico.Count(e => e.Status == StatusEnvioDocumento.Enviado));
        var whats = Assert.Single(historico, e => e.Canal == CanalEnvio.WhatsApp);
        Assert.Equal(StatusEnvioDocumento.Indisponivel, whats.Status);
        Assert.Equal("+5511987654321", whats.Destino);
        Assert.Equal(PapelContatoObra.EngenheiroSeguranca, whats.Papel);
    }

    [Fact]
    public async Task Enviar_FalhaDeEmail_FicaNoHistoricoSemDerrubarOsOutros()
    {
        var (db, _, acidente, gestor, eng) = await CenarioAsync();
        var email = new EmailFalso { FalharPara = "gestor@exemplo.com" };

        await Handler(db, email).Handle(new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id, eng.Id }, null, null, null), CancellationToken.None);

        var falha = Assert.Single(await db.EnviosDocumento.Where(e => e.Status == StatusEnvioDocumento.Falhou).ToListAsync());
        Assert.Equal("gestor@exemplo.com", falha.Destino);
        Assert.Contains("caixa recusou", falha.Erro);
        Assert.Contains(await db.EnviosDocumento.ToListAsync(), e => e.Destino == "eng@exemplo.com" && e.Status == StatusEnvioDocumento.Enviado);
    }

    [Fact]
    public async Task Enviar_OcorrenciaNaoConcluida_Lanca()
    {
        var (db, _, acidente, gestor, _) = await CenarioAsync(StatusAcidente.EmInvestigacao);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(db, new EmailFalso()).Handle(new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id }, null, null, null), CancellationToken.None));
        Assert.Empty(await db.EnviosDocumento.ToListAsync());
    }

    [Fact]
    public async Task Enviar_UsuarioDeOutraObra_Ignorado()
    {
        var (db, _, acidente, gestor, _) = await CenarioAsync();
        var estranho = EquipeDeTeste.Usuario(db, Guid.NewGuid(), "Outro", email: "x@exemplo.com");
        await db.SaveChangesAsync();
        var email = new EmailFalso();

        await Handler(db, email).Handle(new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id, estranho.Id }, null, null, null), CancellationToken.None);

        Assert.Equal(new[] { "gestor@exemplo.com" }, email.Enviados.Select(e => e.Para));
    }

    [Fact]
    public async Task Painel_ListaEquipeDaObra_SegurancaPrimeiro_EHistorico()
    {
        var (db, _, acidente, gestor, eng) = await CenarioAsync();
        await Handler(db, new EmailFalso()).Handle(new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id }, null, null, null), CancellationToken.None);

        var painel = await new ObterEnvioOcorrenciaQueryHandler(db).Handle(new ObterEnvioOcorrenciaQuery(acidente.Id), CancellationToken.None);

        Assert.NotNull(painel);
        Assert.True(painel!.PodeEnviar);
        Assert.Equal(new[] { eng.Id, gestor.Id }, painel.Contatos.Select(c => c.Id));
        Assert.Single(painel.Envios);
    }
}
