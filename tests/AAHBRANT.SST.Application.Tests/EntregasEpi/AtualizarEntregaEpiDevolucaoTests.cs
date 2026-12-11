using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.EntregasEpi.Commands;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.EntregasEpi;

// Devolução de EPI (NR-06): a quantidade devolvida entrava no saldo sem conferência — negativo tirava
// itens do estoque, acima do entregue criava itens do nada, e desfazer/refazer a devolução somava duas vezes.
public class AtualizarEntregaEpiDevolucaoTests
{
    private static readonly DateTime DataDevolucao = new(2026, 10, 25);

    private static async Task<(Trabalhador trabalhador, CatalogoEpi capacete)> SemearAsync(SstDbContext db)
    {
        var trabalhador = new Trabalhador { ObraId = Guid.NewGuid(), Funcao = new Funcao { Nome = "Pedreiro" }, Nome = "Carlos Eduardo", Cpf = "00000000000" };
        var capacete = new CatalogoEpi { Nome = "Capacete de Segurança", VidaUtilEmMeses = 12 };
        db.Trabalhadores.Add(trabalhador);
        db.CatalogoEpis.Add(capacete);
        db.EstoquesEpi.Add(new EstoqueEpi { CatalogoEpiId = capacete.Id, ObraId = trabalhador.ObraId, Saldo = 10 });
        await db.SaveChangesAsync();
        await Nr6DeTeste.SemearAsync(db, trabalhador.Id);
        return (trabalhador, capacete);
    }

    private static AtualizarEntregaEpiCommand Atualizar(Guid id, Trabalhador t, CatalogoEpi c, int quantidade,
        DateTime? dataDevolucao, int? quantidadeDevolucao) =>
        new(id, t.Id, c.Id, new DateTime(2026, 10, 21), dataDevolucao, null, quantidade, quantidadeDevolucao,
            null, null, null, MotivoEntregaEpi.Inicial, null, null);

    private static async Task<Guid> EntregarAsync(SstDbContext db, Trabalhador t, CatalogoEpi c, int quantidade) =>
        await new CriarEntregaEpiCommandHandler(db).Handle(
            new(t.Id, c.Id, new DateTime(2026, 10, 21), null, null, quantidade, null, null, null, MotivoEntregaEpi.Inicial, null, null), default);

    private static async Task<int> SaldoAsync(SstDbContext db, CatalogoEpi c) =>
        (await db.EstoquesEpi.AsNoTracking().SingleAsync(e => e.CatalogoEpiId == c.Id)).Saldo;

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(4)]
    public async Task Handle_QuantidadeDevolvidaForaDoIntervalo_ERecusadaSemMexerNoEstoque(int devolvida)
    {
        var db = DbContextFactory.Criar();
        var (t, capacete) = await SemearAsync(db);
        var id = await EntregarAsync(db, t, capacete, 3);

        await Assert.ThrowsAsync<ValidationException>(() =>
            new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, DataDevolucao, devolvida), default));

        Assert.Equal(7, await SaldoAsync(db, capacete));
        Assert.Null((await db.EntregasEpi.AsNoTracking().SingleAsync(e => e.Id == id)).DataDevolucao);
        Assert.False(await db.MovimentacoesEstoqueEpi.AnyAsync(m => m.Tipo == TipoMovimentacaoEstoqueEpi.DevolucaoEntrada));
    }

    [Fact]
    public async Task Handle_DevolucaoParcial_RepoeSoODevolvidoEGravaMovimentacao()
    {
        var db = DbContextFactory.Criar();
        var (t, capacete) = await SemearAsync(db);
        var id = await EntregarAsync(db, t, capacete, 3);

        await new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, DataDevolucao, 2), default);

        Assert.Equal(9, await SaldoAsync(db, capacete));
        var mov = await db.MovimentacoesEstoqueEpi.SingleAsync(m => m.Tipo == TipoMovimentacaoEstoqueEpi.DevolucaoEntrada);
        Assert.Equal(2, mov.Quantidade);
        Assert.Equal(9, mov.SaldoResultante);
        Assert.Equal(2, (await db.EntregasEpi.AsNoTracking().SingleAsync(e => e.Id == id)).QuantidadeDevolucao);
    }

    [Fact]
    public async Task Handle_DevolucaoSemQuantidade_DevolveTudoOQueFoiEntregue()
    {
        var db = DbContextFactory.Criar();
        var (t, capacete) = await SemearAsync(db);
        var id = await EntregarAsync(db, t, capacete, 3);

        await new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, DataDevolucao, null), default);

        Assert.Equal(10, await SaldoAsync(db, capacete));
    }

    [Fact]
    public async Task Handle_DesfazerADevolucao_ERecusadoParaNaoSomarDuasVezes()
    {
        var db = DbContextFactory.Criar();
        var (t, capacete) = await SemearAsync(db);
        var id = await EntregarAsync(db, t, capacete, 3);
        await new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, DataDevolucao, 3), default);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, null, null), default));

        Assert.Equal(10, await SaldoAsync(db, capacete));
    }

    [Fact]
    public async Task Handle_AlterarQuantidadeDevolvidaDepoisDeRegistrada_ERecusado()
    {
        var db = DbContextFactory.Criar();
        var (t, capacete) = await SemearAsync(db);
        var id = await EntregarAsync(db, t, capacete, 3);
        await new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, DataDevolucao, 1), default);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, DataDevolucao, 3), default));

        Assert.Equal(8, await SaldoAsync(db, capacete));
    }

    [Fact]
    public async Task Handle_ReenviarAMesmaDevolucao_NaoMexeNoEstoque()
    {
        var db = DbContextFactory.Criar();
        var (t, capacete) = await SemearAsync(db);
        var id = await EntregarAsync(db, t, capacete, 3);
        await new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, DataDevolucao, 2), default);

        await new AtualizarEntregaEpiCommandHandler(db).Handle(Atualizar(id, t, capacete, 3, DataDevolucao, 2), default);

        Assert.Equal(9, await SaldoAsync(db, capacete));
    }

    // Validador (pipeline da API).
    private static AtualizarEntregaEpiCommand ComandoValido(int quantidade, int? devolvida) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DataNaoFuturaExtensions.HojeBrasilia(),
            devolvida is null ? null : DataNaoFuturaExtensions.HojeBrasilia(), null, quantidade, devolvida,
            null, null, null, MotivoEntregaEpi.Inicial, null, null);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(6)]
    public void Validator_QuantidadeDevolvidaInvalida_RetornaErro(int devolvida)
    {
        var resultado = new AtualizarEntregaEpiCommandValidator().Validate(ComandoValido(5, devolvida));

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, e => e.PropertyName == nameof(AtualizarEntregaEpiCommand.QuantidadeDevolucao));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(5)]
    public void Validator_QuantidadeDevolvidaValida_NaoRetornaErro(int? devolvida)
    {
        var resultado = new AtualizarEntregaEpiCommandValidator().Validate(ComandoValido(5, devolvida));

        Assert.True(resultado.IsValid, string.Join("; ", resultado.Errors.Select(e => e.ErrorMessage)));
    }
}
