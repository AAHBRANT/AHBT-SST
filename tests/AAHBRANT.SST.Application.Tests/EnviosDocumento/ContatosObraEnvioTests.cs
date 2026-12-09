using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.EnviosDocumento;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.EnviosDocumento;

public class ContatosObraEnvioTests
{
    private static IAppDbContext CriarDb(string nome)
    {
        var options = new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase($"envios-{nome}-{Guid.NewGuid()}").Options;
        return new SstDbContext(options, new CurrentUserService());
    }

    private static async Task<Obra> SemearObraAsync(IAppDbContext db)
    {
        var obra = new Obra { Codigo = "OB-1", Nome = "Obra Teste" };
        db.Obras.Add(obra);
        await db.SaveChangesAsync();
        return obra;
    }

    private static SalvarContatoObraCommand Comando(Guid obraId, PapelContatoObra papel = PapelContatoObra.Gestor,
        string? email = "gestor@exemplo.com", string? whatsApp = null, CanalPreferidoContato canal = CanalPreferidoContato.Email,
        bool consentimento = false, Guid? id = null) =>
        new(obraId, id, papel, "Fulano", "Gestor", whatsApp, email, true, true, false, false, canal, null, null, null, consentimento, "Técnico");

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

    // ---------- Validador ----------

    [Fact]
    public void Validador_RejeitaEmailInvalido()
    {
        var r = new SalvarContatoObraCommandValidator().Validate(Comando(Guid.NewGuid(), email: "nao-e-email"));
        Assert.Contains(r.Errors, e => e.ErrorMessage == "E-mail inválido.");
    }

    [Fact]
    public void Validador_RejeitaWhatsAppSemDdd()
    {
        var r = new SalvarContatoObraCommandValidator().Validate(
            Comando(Guid.NewGuid(), whatsApp: "98765-4321", canal: CanalPreferidoContato.Ambos));
        Assert.Contains(r.Errors, e => e.ErrorMessage.StartsWith("WhatsApp inválido"));
    }

    [Fact]
    public void Validador_CanalWhatsAppExigeNumero()
    {
        var r = new SalvarContatoObraCommandValidator().Validate(Comando(Guid.NewGuid(), canal: CanalPreferidoContato.WhatsApp));
        Assert.Contains(r.Errors, e => e.ErrorMessage.Contains("informe o número"));
    }

    [Fact]
    public void Validador_AceitaContatoCompleto() =>
        Assert.True(new SalvarContatoObraCommandValidator().Validate(
            Comando(Guid.NewGuid(), whatsApp: "(11) 98765-4321", canal: CanalPreferidoContato.Ambos)).IsValid);

    // ---------- Unicidade por papel ----------

    [Fact]
    public async Task Salvar_SegundoContatoNoMesmoPapel_Lanca()
    {
        var db = CriarDb(nameof(Salvar_SegundoContatoNoMesmoPapel_Lanca));
        var obra = await SemearObraAsync(db);
        var handler = new SalvarContatoObraCommandHandler(db);
        await handler.Handle(Comando(obra.Id), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(Comando(obra.Id, email: "outro@exemplo.com"), CancellationToken.None));
        Assert.Contains("já tem um contato ativo neste papel", ex.Message);
    }

    [Fact]
    public async Task Salvar_PapeisDiferentesEEdicaoDoMesmo_Permitidos()
    {
        var db = CriarDb(nameof(Salvar_PapeisDiferentesEEdicaoDoMesmo_Permitidos));
        var obra = await SemearObraAsync(db);
        var handler = new SalvarContatoObraCommandHandler(db);
        var gestor = await handler.Handle(Comando(obra.Id), CancellationToken.None);
        await handler.Handle(Comando(obra.Id, PapelContatoObra.Engenheiro, "eng@exemplo.com"), CancellationToken.None);

        var editado = await handler.Handle(Comando(obra.Id, email: "NOVO@Exemplo.com", id: gestor.Id), CancellationToken.None);

        Assert.Equal("novo@exemplo.com", editado.Email);
        Assert.Equal(2, await db.ContatosObra.CountAsync());
    }

    [Fact]
    public async Task Salvar_AposRemover_PermiteNovoNoMesmoPapel()
    {
        var db = CriarDb(nameof(Salvar_AposRemover_PermiteNovoNoMesmoPapel));
        var obra = await SemearObraAsync(db);
        var handler = new SalvarContatoObraCommandHandler(db);
        var gestor = await handler.Handle(Comando(obra.Id), CancellationToken.None);
        await new RemoverContatoObraCommandHandler(db).Handle(new RemoverContatoObraCommand(obra.Id, gestor.Id), CancellationToken.None);

        var novo = await handler.Handle(Comando(obra.Id, email: "novo@exemplo.com"), CancellationToken.None);

        Assert.NotEqual(gestor.Id, novo.Id);
    }

    [Fact]
    public async Task Salvar_ConsentimentoRegistraDataEAutor_ENormalizaWhatsApp()
    {
        var db = CriarDb(nameof(Salvar_ConsentimentoRegistraDataEAutor_ENormalizaWhatsApp));
        var obra = await SemearObraAsync(db);

        var dto = await new SalvarContatoObraCommandHandler(db).Handle(
            Comando(obra.Id, whatsApp: "(11) 98765-4321", canal: CanalPreferidoContato.Ambos, consentimento: true), CancellationToken.None);

        Assert.Equal("+5511987654321", dto.WhatsApp);
        Assert.NotNull(dto.ConsentimentoWhatsAppEm);
        Assert.Equal("Técnico", dto.ConsentimentoWhatsAppRegistradoPor);
    }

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

    private static async Task<(IAppDbContext Db, Obra Obra, Acidente Acidente, ContatoObraDto Gestor, ContatoObraDto Eng)> CenarioAsync(
        string nome, StatusAcidente status = StatusAcidente.Concluido)
    {
        var db = CriarDb(nome);
        var obra = await SemearObraAsync(db);
        var acidente = new Acidente { ObraId = obra.Id, Local = "Bloco A", Descricao = "Queda de material", Status = status, Data = new DateTime(2026, 12, 1) };
        db.Acidentes.Add(acidente);
        await db.SaveChangesAsync();
        var h = new SalvarContatoObraCommandHandler(db);
        var gestor = await h.Handle(Comando(obra.Id), CancellationToken.None);
        var eng = await h.Handle(Comando(obra.Id, PapelContatoObra.Engenheiro, "eng@exemplo.com", "(11) 98765-4321",
            CanalPreferidoContato.Ambos, consentimento: true), CancellationToken.None);
        return (db, obra, acidente, gestor, eng);
    }

    private static EnviarOcorrenciaCommandHandler Handler(IAppDbContext db, EmailFalso email) =>
        new(db, new PdfFalso(), new ICanalEnvio[] { new CanalEnvioEmail(email), new CanalEnvioWhatsAppIndisponivel() });

    [Fact]
    public async Task Enviar_RegistraHistoricoPorDestinatarioECanal_WhatsAppIndisponivel()
    {
        var (db, obra, acidente, gestor, eng) = await CenarioAsync(nameof(Enviar_RegistraHistoricoPorDestinatarioECanal_WhatsAppIndisponivel));
        var email = new EmailFalso();

        var resultado = await Handler(db, email).Handle(
            new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id, eng.Id }, "Segue", null, "Técnica Ana"), CancellationToken.None);

        Assert.Equal(3, resultado.Count); // gestor e-mail, engenheiro e-mail + WhatsApp
        Assert.Equal(new[] { "gestor@exemplo.com", "eng@exemplo.com" }, email.Enviados.Select(e => e.Para));
        Assert.All(email.Enviados, e => Assert.Equal(1, e.Anexos));

        var historico = await db.EnviosDocumento.ToListAsync();
        Assert.Equal(3, historico.Count);
        Assert.All(historico, e =>
        {
            Assert.Equal(TipoDocumentoEnvio.Ocorrencia, e.TipoDocumento);
            Assert.Equal(acidente.Id, e.DocumentoId);
            Assert.Equal(obra.Id, e.ObraId);
            Assert.Equal("Técnica Ana", e.EnviadoPorNome);
        });
        Assert.Equal(2, historico.Count(e => e.Status == StatusEnvioDocumento.Enviado));
        var whats = Assert.Single(historico, e => e.Canal == CanalEnvio.WhatsApp);
        Assert.Equal(StatusEnvioDocumento.Indisponivel, whats.Status);
        Assert.Equal("+5511987654321", whats.Destino);
    }

    [Fact]
    public async Task Enviar_FalhaDeEmail_FicaNoHistoricoSemDerrubarOsOutros()
    {
        var (db, _, acidente, gestor, eng) = await CenarioAsync(nameof(Enviar_FalhaDeEmail_FicaNoHistoricoSemDerrubarOsOutros));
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
        var (db, _, acidente, gestor, _) = await CenarioAsync(nameof(Enviar_OcorrenciaNaoConcluida_Lanca), StatusAcidente.EmInvestigacao);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(db, new EmailFalso()).Handle(new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id }, null, null, null), CancellationToken.None));
        Assert.Empty(await db.EnviosDocumento.ToListAsync());
    }

    [Fact]
    public async Task Enviar_ContatoDeOutraObra_Ignorado()
    {
        var (db, _, acidente, gestor, _) = await CenarioAsync(nameof(Enviar_ContatoDeOutraObra_Ignorado));
        var outra = new Obra { Codigo = "OB-2", Nome = "Outra" };
        db.Obras.Add(outra);
        await db.SaveChangesAsync();
        var estranho = await new SalvarContatoObraCommandHandler(db).Handle(Comando(outra.Id, email: "x@exemplo.com"), CancellationToken.None);
        var email = new EmailFalso();

        await Handler(db, email).Handle(new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id, estranho.Id }, null, null, null), CancellationToken.None);

        Assert.Equal(new[] { "gestor@exemplo.com" }, email.Enviados.Select(e => e.Para));
    }

    [Fact]
    public async Task Painel_ListaContatosQueRecebemOcorrenciasEHistorico()
    {
        var (db, _, acidente, gestor, eng) = await CenarioAsync(nameof(Painel_ListaContatosQueRecebemOcorrenciasEHistorico));
        await Handler(db, new EmailFalso()).Handle(new EnviarOcorrenciaCommand(acidente.Id, new() { gestor.Id }, null, null, null), CancellationToken.None);

        var painel = await new ObterEnvioOcorrenciaQueryHandler(db).Handle(new ObterEnvioOcorrenciaQuery(acidente.Id), CancellationToken.None);

        Assert.NotNull(painel);
        Assert.True(painel!.PodeEnviar);
        Assert.Equal(new[] { gestor.Id, eng.Id }, painel.Contatos.Select(c => c.Id));
        Assert.Single(painel.Envios);
    }
}
