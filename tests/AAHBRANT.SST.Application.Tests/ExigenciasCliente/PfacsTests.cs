using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Documentos;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.ExigenciasCliente;

public class PfacsTests
{
    private static readonly byte[] Pdf = "%PDF-1.4 teste"u8.ToArray();

    private static async Task<(SstDbContext Db, Obra Obra)> PrepararAsync(bool ativa = true)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "072", Nome = "Caxitu", ExigenciasInterCementDesde = ativa ? new DateTime(2026, 12, 21) : null };
        db.Obras.Add(obra);
        await db.SaveChangesAsync();
        return (db, obra);
    }

    private static Task<Guid> CriarAsync(SstDbContext db, Guid obraId, Guid? atividadeId = null, string? nome = "Escavação da vala", Guid? copiar = null) =>
        new CriarPfacsCommandHandler(db, new GeradorNumeroDocumentoService(db)).Handle(new(obraId, atividadeId, nome, copiar), default);

    private static Task<PfacsDto> LerAsync(SstDbContext db, Guid id) => new ObterPfacsQueryHandler(db).Handle(new(id), default);

    private static SalvarPfacsCommand Salvar(PfacsDto p, DateTime? vencimento = null, string? area = "Expedição") =>
        new(p.Id, p.AtividadeNome, area, null, false, 1, p.DataElaboracao, vencimento ?? p.DataElaboracao.AddDays(30), p.Conteudo, p.Versao);

    private static ConteudoPfacs Completo()
    {
        var c = RegrasPfacs.Inicial();
        List<RiscoPfacs> riscos = [new() { Perigo = "Soterramento", Medidas = "Escoramento" }];
        AssinantePfacs Quem(string n) => new() { Nome = n, Cargo = "Cargo" };
        c.AtividadesCriticas = ["ESCAVACAO"];
        c.Participantes = [new() { Nome = "Pessoa A", Empresa = "AAHBRANT" }];
        c.Escopo = c.Turnos = c.FerramentasManuais = c.FerramentasEletricas = c.EquipamentosEspeciais = c.EquipamentosResgate = c.Epcs = c.Epis = c.Normas = c.PlanoEmergencia = "Texto";
        c.RecursosHumanos = [new() { Cargo = "Servente", Quantidade = 2, Empresa = "AAHBRANT", Horario = "07:00 às 17:00" }];
        c.Responsaveis = [new() { Nome = "Pessoa B", Cargo = "Encarregado", Empresa = "AAHBRANT", Turno = "Diurno" }];
        c.SemTerceiros = true;
        c.RiscosPremissas = riscos;
        c.Etapas = [new() { Titulo = "Escavar", Passos = "Escavar a vala", Riscos = riscos }];
        c.Liderancas.ForEach(l => l.Nomes = "Pessoa B");
        c.Elaborador = Quem("Pessoa A"); c.Aprovador = Quem("Pessoa B"); c.AprovadorSst = Quem("Pessoa C");
        c.Executantes = [new() { Nome = "Pessoa D", AreaEmpresa = "Civil / AAHBRANT" }];
        return c;
    }

    [Fact]
    public async Task ObraSemInterCement_NaoCriaNemLista()
    {
        var (db, obra) = await PrepararAsync(ativa: false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CriarAsync(db, obra.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ListarPfacsQueryHandler(db).Handle(new(obra.Id), default));
    }

    [Fact]
    public async Task Novo_VemNumeradoComMomentosEPremissasDoFormulario()
    {
        var (db, obra) = await PrepararAsync();
        var p = await LerAsync(db, await CriarAsync(db, obra.Id));
        Assert.Matches(@"^PFACS-\d{4}-0001$", p.Numero);
        Assert.Equal(["Diária", "Integral", "Diária", "Diária", "Na Emissão"], p.Conteudo.Liderancas.Select(l => l.Frequencia));
        Assert.Contains("inspeção elétrica", p.Conteudo.Premissas);
        Assert.Equal(11, p.Atividades.Count);
        Assert.NotEmpty(p.Pendencias);
    }

    [Theory]
    [InlineData("ANDAIME", new[] { TipoAnexoPfacs.ProjetoAndaimeArt })]
    [InlineData("ICAMENTO", new[] { TipoAnexoPfacs.PlanoRigging })]
    [InlineData("DEMOLICAO", new[] { TipoAnexoPfacs.PlanoDemolicaoArt })]
    [InlineData("RAPEL", new[] { TipoAnexoPfacs.AncoragemArt, TipoAnexoPfacs.ControleCordas })]
    [InlineData("ESCAVACAO", new TipoAnexoPfacs[0])]
    [InlineData("TELHADO", new TipoAnexoPfacs[0])]
    public void AnexosExigidos_SeguemOFormulario(string codigo, TipoAnexoPfacs[] esperados) =>
        Assert.Equal(esperados, RegrasPfacs.AnexosExigidos(new() { AtividadesCriticas = [codigo] }));

    [Fact]
    public async Task Pendencias_SomemQuandoCompleto_EAnexoVoltaAoRemover()
    {
        var (db, obra) = await PrepararAsync();
        var id = await CriarAsync(db, obra.Id);
        var p = await LerAsync(db, id);
        p.Conteudo = Completo();
        await new SalvarPfacsCommandHandler(db).Handle(Salvar(p), default);
        Assert.Empty((await LerAsync(db, id)).Pendencias);

        p = await LerAsync(db, id);
        p.Conteudo.AtividadesCriticas.Add("ICAMENTO");
        await new SalvarPfacsCommandHandler(db).Handle(Salvar(p), default);
        Assert.Equal("Anexe: Plano de rigging ou plano de içamento.", Assert.Single((await LerAsync(db, id)).Pendencias).Texto);

        var anexo = await new AnexarPfacsCommandHandler(db).Handle(new(id, TipoAnexoPfacs.PlanoRigging, new("rigging.pdf", "application/pdf", Pdf)), default);
        Assert.Empty((await LerAsync(db, id)).Pendencias);
        Assert.Equal(0, Assert.Single(await new ListarPfacsQueryHandler(db).Handle(new(obra.Id), default)).Pendencias);
        await new RemoverAnexoPfacsCommandHandler(db).Handle(new(id, anexo), default);
        Assert.Single((await LerAsync(db, id)).Pendencias);
    }

    [Fact]
    public async Task Salvar_VersaoAntiga_NaoApagaOTrabalhoDoOutro()
    {
        var (db, obra) = await PrepararAsync();
        var p = await LerAsync(db, await CriarAsync(db, obra.Id));
        await new SalvarPfacsCommandHandler(db).Handle(Salvar(p, area: "Área 1"), default);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SalvarPfacsCommandHandler(db).Handle(Salvar(p, area: "Área 2"), default));
        Assert.Equal("Área 1", (await LerAsync(db, p.Id)).Area);
    }

    [Fact]
    public async Task Salvar_ExecutanteDeOutraObra_Recusa()
    {
        var (db, obra) = await PrepararAsync();
        var p = await LerAsync(db, await CriarAsync(db, obra.Id));
        p.Conteudo.Executantes = [new() { TrabalhadorId = Guid.NewGuid(), Nome = "Fora" }];
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SalvarPfacsCommandHandler(db).Handle(Salvar(p), default));
    }

    [Fact]
    public void Validador_RecusaVencimentoAntesEAtividadeDesconhecida()
    {
        var hoje = new DateTime(2026, 12, 30);
        var v = new SalvarPfacsCommandValidator();
        SalvarPfacsCommand C(DateTime? venc, params string[] ativ) => new(Guid.NewGuid(), "Vala", null, null, false, 0, hoje, venc, new() { AtividadesCriticas = [.. ativ] }, "1");
        Assert.True(v.Validate(C(hoje, "ESCAVACAO")).IsValid);
        Assert.False(v.Validate(C(hoje.AddDays(-1), "ESCAVACAO")).IsValid);
        Assert.False(v.Validate(C(null, "INVENTADA")).IsValid);
    }

    [Fact]
    public async Task Copia_NaoLevaVencimentoAnexoNemEquipe()
    {
        var (db, obra) = await PrepararAsync();
        var origem = await CriarAsync(db, obra.Id);
        var p = await LerAsync(db, origem);
        p.Conteudo = Completo();
        await new SalvarPfacsCommandHandler(db).Handle(Salvar(p), default);
        await new AnexarPfacsCommandHandler(db).Handle(new(origem, TipoAnexoPfacs.Outro, new("a.pdf", "application/pdf", Pdf)), default);

        var copia = await LerAsync(db, await CriarAsync(db, obra.Id, nome: null, copiar: origem));
        Assert.NotEqual(p.Numero, copia.Numero);
        Assert.Equal("Texto", copia.Conteudo.Escopo);
        Assert.Equal("Escavação da vala", copia.AtividadeNome);
        Assert.Null(copia.DataVencimento);
        Assert.Empty(copia.Anexos);
        Assert.Empty(copia.Conteudo.Executantes);
        Assert.Equal(0, copia.Revisao);
    }

    [Fact]
    public async Task Sugestao_TrazEquipeEpiEMedidaValidada_SemAPendente()
    {
        var (db, obra) = await PrepararAsync();
        var funcao = new Funcao { Nome = "Servente" };
        var epi = new CatalogoEpi { Nome = "Botina" };
        var perigo = new Perigo { Nome = "Soterramento" };
        var atividade = new Atividade { ObraId = obra.Id, Nome = "Escavação", Descricao = "Abrir vala", Ferramentas = "Pá; Martelete; Escavadeira" };
        var risco = new Risco { AtividadeId = atividade.Id, PerigoId = perigo.Id };
        risco.Medidas.Add(new() { Texto = "Escorar", Status = StatusMedidaPrevencao.Validada });
        risco.Medidas.Add(new() { Texto = "Sugestão pendente", Status = StatusMedidaPrevencao.Pendente });
        Trabalhador T(string n) => new() { Nome = n, ObraId = obra.Id, FuncaoId = funcao.Id, Cpf = "", Turno = "Diurno" };
        var (a, b) = (T("A"), T("B"));
        db.AddRange(funcao, epi, perigo, atividade, risco, a, b, new MatrizEpiFuncao { ObraId = obra.Id, FuncaoId = funcao.Id, CatalogoEpiId = epi.Id });
        await db.SaveChangesAsync();

        var id = await CriarAsync(db, obra.Id, atividade.Id, null);
        var s = await new SugerirPfacsQueryHandler(db).Handle(new(id, [a.Id, b.Id], ["ESCAVACAO"]), default);
        var rh = Assert.Single(s.Conteudo.RecursosHumanos);
        Assert.Equal(("Servente", 2, "Diurno"), (rh.Cargo, rh.Quantidade, rh.Horario));
        Assert.Equal("Botina", s.Conteudo.Epis);
        Assert.Equal(("Pá", "Martelete", "Escavadeira"), (s.Conteudo.FerramentasManuais, s.Conteudo.FerramentasEletricas, s.Conteudo.EquipamentosEspeciais));
        Assert.Equal("Escorar", Assert.Single(Assert.Single(s.Conteudo.Etapas).Riscos).Medidas);
        Assert.Contains("BR-ST-PR-016", s.Conteudo.Normas);
        Assert.Contains(s.Avisos, x => x.Contains("PGR da obra ainda não foi aprovado"));
    }

    [Fact]
    public async Task Excluir_SomeDaLista()
    {
        var (db, obra) = await PrepararAsync();
        await new ExcluirPfacsCommandHandler(db).Handle(new(await CriarAsync(db, obra.Id)), default);
        Assert.Empty(await new ListarPfacsQueryHandler(db).Handle(new(obra.Id), default));
        Assert.Equal(1, await db.Pfacs.IgnoreQueryFilters().CountAsync());
    }
}
