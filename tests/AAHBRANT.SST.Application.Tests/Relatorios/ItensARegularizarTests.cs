using AAHBRANT.SST.Application.Alertas.Motor;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.LeituraIa;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Domain.Interfaces;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.Relatorios;

// Itens a regularizar no WhatsApp (11/12/2026): resumo no modelo itens_a_regularizar, só com o modelo aprovado,
// botão para a tela com ?wa= e a mesma lista na tela Itens a regularizar.
public class ItensARegularizarTests
{
    private static readonly DateTime SextaAs8 = new(2026, 10, 16, 8, 0, 0);

    private sealed class EmailFalso : IEmailService
    {
        public List<string> Para { get; } = new();
        public Task EnviarAsync(string para, string assunto, string corpoHtml, CancellationToken ct = default)
        {
            Para.Add(para);
            return Task.CompletedTask;
        }
        public Task EnviarAsync(string para, string assunto, string corpoHtml, IReadOnlyList<AnexoEmail> anexos, CancellationToken ct = default)
            => EnviarAsync(para, assunto, corpoHtml, ct);
    }

    private sealed class FilaFalsa : IFilaNotificacaoTeams
    {
        public Task EnfileirarAsync(NotificacaoTeamsMensagem mensagem, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class WhatsAppFalso : IWhatsAppService
    {
        public string? Status { get; set; } = "APPROVED";
        public List<MensagemModeloWhatsApp> Enviadas { get; } = new();
        public int Midias { get; private set; }
        public bool Configurado => true;
        public Task<string> EnviarMidiaAsync(byte[] arquivo, string tipoConteudo, string nomeArquivo, CancellationToken ct = default)
        {
            Midias++;
            return Task.FromResult("midia-1");
        }
        public Task<string> EnviarModeloAsync(MensagemModeloWhatsApp mensagem, CancellationToken ct = default)
        {
            Enviadas.Add(mensagem);
            return Task.FromResult($"wamid.{Enviadas.Count}");
        }
        public Task<string?> StatusModeloAsync(string modelo, CancellationToken ct = default) => Task.FromResult(Status);
    }

    private sealed class UsuarioLogado : ICurrentUserService
    {
        public UsuarioLogado(Guid? id) => UsuarioId = id;
        public bool TemAcessoGlobal => true;
        public IReadOnlyList<Guid> ObrasPermitidas => Array.Empty<Guid>();
        public Guid? UsuarioId { get; private set; }
        public void DefinirUsuarioId(Guid? usuarioId) => UsuarioId = usuarioId;
        public void DefinirEscopo(bool temAcessoGlobal, IReadOnlyList<Guid> obrasPermitidas) { }
    }

    private sealed record Cenario(SstDbContext Db, Usuario TecA, Usuario TecB, Obra ObraA, Obra ObraB)
    {
        public IAlertaOrigemProvider[] Providers() => new IAlertaOrigemProvider[]
        {
            new PgrAlertaProvider(Db), new PcmsoAlertaProvider(Db), new AsoAlertaProvider(Db), new TreinamentoAlertaProvider(Db),
        };
    }

    // Obra A: PGR com término em 10/10 (6 dias) e ASO de João com validade em 01/09 (45 dias). Obra B: PGR em 15/10.
    // Téc A tem WhatsApp com autorização; Téc B não.
    private static async Task<Cenario> MontarAsync(string nome)
    {
        var db = new SstDbContext(new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(nome).Options, new CurrentUserService());
        var obraA = new Obra { Codigo = "A", Nome = "Beira Rio", Status = StatusObra.EmAndamento };
        var obraB = new Obra { Codigo = "B", Nome = "Ponte Rio Cuiá", Status = StatusObra.EmAndamento };
        var tecnico = new PerfilAcesso { Tipo = TipoPerfilAcesso.TecnicoSeguranca, Nome = "Técnico" };
        var tecA = new Usuario { Nome = "Wellington Lourenço", Email = "teca@x.com", WhatsApp = "+5583991734606", ConsentimentoWhatsAppEm = SextaAs8 };
        var tecB = new Usuario { Nome = "Téc B", Email = "tecb@x.com" };
        var joao = new Trabalhador { Nome = "João da Silva", Cpf = "52998224725", ObraId = obraA.Id, Situacao = SituacaoTrabalhador.Ativo };
        db.Obras.AddRange(obraA, obraB);
        db.PerfisAcesso.Add(tecnico);
        db.Usuarios.AddRange(tecA, tecB);
        await db.SaveChangesAsync();
        joao.ObraId = obraA.Id;
        db.Trabalhadores.Add(joao);
        db.UsuariosPerfilObra.AddRange(
            new UsuarioPerfilObra { UsuarioId = tecA.Id, PerfilAcessoId = tecnico.Id, ObraId = obraA.Id },
            new UsuarioPerfilObra { UsuarioId = tecB.Id, PerfilAcessoId = tecnico.Id, ObraId = obraB.Id });
        db.Pgrs.AddRange(
            new Pgr { ObraId = obraA.Id, Nome = "PGR Beira Rio", Status = StatusPgr.Vigente, DataTermino = new DateTime(2026, 10, 10) },
            new Pgr { ObraId = obraB.Id, Nome = "PGR Ponte", Status = StatusPgr.Vigente, DataTermino = new DateTime(2026, 10, 15) });
        await db.SaveChangesAsync();
        db.Asos.Add(new Aso { TrabalhadorId = joao.Id, DataExame = new DateTime(2025, 9, 1), DataValidade = new DateTime(2026, 9, 1) });
        await db.SaveChangesAsync();
        await DestinatariosEnvio.SemearIniciaisAsync(db, null, default);
        return new Cenario(db, tecA, tecB, obraA, obraB);
    }

    private static EnviarAvisoDocumentosVencidosCommandHandler Handler(Cenario c, IWhatsAppService? whatsapp, EmailFalso? email = null) =>
        new(c.Db, c.Providers(), email ?? new EmailFalso(), new FilaFalsa(),
            NullLogger<EnviarAvisoDocumentosVencidosCommandHandler>.Instance, null, whatsapp);

    [Fact]
    public async Task Modelo_aprovado_manda_resumo_no_WhatsApp_com_logo_e_botao_para_a_tela()
    {
        var c = await MontarAsync(nameof(Modelo_aprovado_manda_resumo_no_WhatsApp_com_logo_e_botao_para_a_tela));
        var wa = new WhatsAppFalso();
        var email = new EmailFalso();

        await Handler(c, wa, email).Handle(new EnviarAvisoDocumentosVencidosCommand(SextaAs8), default);

        // Só quem tem WhatsApp com autorização recebe no WhatsApp; o e-mail continua para todos.
        var m = Assert.Single(wa.Enviadas);
        Assert.Equal(ItensARegularizar.Modelo, m.Modelo);
        Assert.Equal("+5583991734606", m.Destino);
        Assert.Equal(TipoCabecalhoWhatsApp.Imagem, m.Cabecalho);
        Assert.Equal(1, wa.Midias);
        Assert.Equal("Wellington", m.ParametrosCorpo[0]);
        Assert.Equal("2 itens", m.ParametrosCorpo[1]);
        Assert.Equal("PGR: 1 · ASO: 1", m.ParametrosCorpo[2]);
        Assert.Equal("Beira Rio: 2", m.ParametrosCorpo[3]);
        Assert.StartsWith("ASO", m.ParametrosCorpo[4]);
        Assert.EndsWith("(Beira Rio), há 45 dias", m.ParametrosCorpo[4]);
        Assert.All(m.ParametrosCorpo, p => Assert.DoesNotContain("\n", p));
        Assert.Equal(new[] { "tecb@x.com", "teca@x.com" }, email.Para.OrderByDescending(p => p));

        // O botão leva o token do rastreio: o clique fica registrado.
        var r = await c.Db.RastreiosEnvioWhatsApp.SingleAsync();
        Assert.Equal($"itens-a-regularizar?wa={r.Token}", m.ParametroBotaoUrl);
        Assert.Equal(ItensARegularizar.EntidadeTipo, r.EntidadeTipo);
        Assert.Equal(c.TecA.Id, r.UsuarioId);
        Assert.Equal("wamid.1", r.MensagemId);
        Assert.Equal("4606", r.TelefoneFinal);
    }

    [Fact]
    public async Task Modelo_em_analise_na_Meta_nao_manda_WhatsApp_e_o_email_sai_normalmente()
    {
        var c = await MontarAsync(nameof(Modelo_em_analise_na_Meta_nao_manda_WhatsApp_e_o_email_sai_normalmente));
        var wa = new WhatsAppFalso { Status = "PENDING" };
        var email = new EmailFalso();

        await Handler(c, wa, email).Handle(new EnviarAvisoDocumentosVencidosCommand(SextaAs8), default);

        Assert.Empty(wa.Enviadas);
        Assert.Empty(await c.Db.RastreiosEnvioWhatsApp.ToListAsync());
        Assert.Equal(2, email.Para.Count);
    }

    [Fact]
    public async Task Canal_WhatsApp_desmarcado_nao_manda_WhatsApp()
    {
        var c = await MontarAsync(nameof(Canal_WhatsApp_desmarcado_nao_manda_WhatsApp));
        var config = await c.Db.ConfiguracoesEnvioAgendado.FirstOrDefaultAsync(x => x.Tipo == TipoRelatorio.AvisoDocumentosVencidos);
        if (config is null) c.Db.ConfiguracoesEnvioAgendado.Add(config = new ConfiguracaoEnvioAgendado { Tipo = TipoRelatorio.AvisoDocumentosVencidos, Ligado = true });
        config.Canais = CanaisEnvio.Email;
        await c.Db.SaveChangesAsync();
        var wa = new WhatsAppFalso();

        await Handler(c, wa).Handle(new EnviarAvisoDocumentosVencidosCommand(SextaAs8), default);

        Assert.Empty(wa.Enviadas);
    }

    [Fact]
    public async Task Tela_mostra_a_mesma_lista_do_aviso_so_das_obras_da_pessoa_mais_antigo_primeiro()
    {
        var c = await MontarAsync(nameof(Tela_mostra_a_mesma_lista_do_aviso_so_das_obras_da_pessoa_mais_antigo_primeiro));
        var handler = new ListarItensARegularizarQueryHandler(c.Db, c.Providers(), new UsuarioLogado(c.TecA.Id));

        var r = await handler.Handle(new ListarItensARegularizarQuery(SextaAs8), default);

        Assert.True(r.RecebeAviso);
        Assert.Equal(new[] { "ASO", "PGR" }, r.Itens.Select(i => i.Tipo));
        Assert.All(r.Itens, i => Assert.Equal("Beira Rio", i.Obra));
        Assert.Equal(45, r.Itens[0].Dias);
        Assert.StartsWith("/pessoas/", r.Itens[0].Caminho);
        Assert.StartsWith("/prevencao/pgr/", r.Itens[1].Caminho);
    }

    [Fact]
    public void Um_item_so_fica_no_singular()
    {
        var item = new ItemVencido("Treinamento", Guid.NewGuid(), "NR-35 de João da Silva", Guid.NewGuid(), "Ponte Rio Cuiá",
            new DateTime(2026, 10, 15), 1, "Treinamento", Array.Empty<DivergenciaLeituraIa>());

        var p = ItensARegularizar.Parametros("Wellington Lourenço", new List<ItemVencido> { item });

        Assert.Equal("1 item", p[1]);
        Assert.Equal("Treinamento: 1", p[2]);
        Assert.Equal("Ponte Rio Cuiá: 1", p[3]);
        Assert.Equal("NR-35 de João da Silva (Ponte Rio Cuiá), há 1 dia", p[4]);
    }
}
