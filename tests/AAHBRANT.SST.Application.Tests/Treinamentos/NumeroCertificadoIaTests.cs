using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Application.Treinamentos.Commands;
using AAHBRANT.SST.Application.Treinamentos.LeituraCertificado;
using AAHBRANT.SST.Application.Treinamentos.NumeroCertificadoIa;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Treinamentos;

// Releitura com IA dos certificados sem número (18/12/2026): a IA só sugere; o número vai para o treinamento
// quando o técnico confirma.
public class NumeroCertificadoIaTests
{
    private static readonly byte[] PdfValido = { 0x25, 0x50, 0x44, 0x46, 0x01, 0x02 };

    private sealed class IaFalsa : ILeitorCertificadoIa
    {
        public CertificadoLidoIa Resposta { get; set; } = Lido("Rafael Moura Prado", "NR-06 Uso de EPI", new DateTime(2026, 9, 16), "PRV-0457");
        public int Chamadas { get; private set; }
        public Task<CertificadoLidoIa> LerAsync(byte[]? imagemJpeg, string? textoPdf, IReadOnlyList<string> cursos, CancellationToken ct)
        {
            Chamadas++;
            return Task.FromResult(Resposta);
        }
    }

    private sealed class ArquivoFalso : IProcessadorArquivoCertificado
    {
        public byte[]? ImagemParaLeitura(byte[] conteudo, string contentType) => new byte[] { 1 };
        public string? TextoPdf(byte[] conteudo, string contentType) => null;
        public (byte[] Conteudo, string ContentType) Girar(byte[] conteudo, string contentType, int graus) => (conteudo, contentType);
    }

    private sealed class FilaFalsa : IFilaReleituraCertificado
    {
        public List<Guid> Itens { get; } = new();
        public ValueTask EnfileirarAsync(Guid treinamentoId, CancellationToken ct = default)
        {
            Itens.Add(treinamentoId);
            return ValueTask.CompletedTask;
        }
    }

    private static CertificadoLidoIa Lido(string? nome, string? curso, DateTime? data, string? numero) =>
        new(0, curso, "NR-06", data, 8, "Instituto X", "Fulano", null, numero, nome);

    private static async Task<(SstDbContext Db, Guid TreinamentoId)> SemearAsync(string? numero = null, bool comArquivo = true)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "OB1", Nome = "Ponte Rio Cuiá" };
        var trabalhador = new Trabalhador { Nome = "Rafael Moura Prado", ObraId = obra.Id };
        var curso = new CursoTreinamento { Nome = "NR-06 Uso de EPI", NormaReferencia = "NR-06", AtendeNr6 = true, ValidadeEmMeses = 12 };
        var treinamento = new Treinamento
        {
            TrabalhadorId = trabalhador.Id,
            CursoTreinamentoId = curso.Id,
            DataRealizacao = new DateTime(2026, 9, 16),
            DataValidade = new DateTime(2027, 9, 16),
            CargaHorariaRealizada = 8,
            NumeroCertificado = numero,
            OrigemCertificado = OrigemCertificadoTreinamento.Externo,
        };
        db.AddRange(obra, trabalhador, curso, treinamento);
        if (comArquivo)
            db.ArquivosCertificadoTreinamento.Add(new ArquivoCertificadoTreinamento
            {
                TreinamentoId = treinamento.Id, NomeArquivo = "cert.pdf", ContentType = "application/pdf",
                Conteudo = PdfValido, TamanhoBytes = PdfValido.Length,
            });
        await db.SaveChangesAsync();
        return (db, treinamento.Id);
    }

    [Fact]
    public void Classificar_TudoConfere_ConfiavelSemAviso()
    {
        var l = new LeituraNumeroCertificado();
        LeitorNumeroCertificado.Classificar(l, Lido("Rafael M. Prado", "NR-06 Uso de EPI", new DateTime(2026, 9, 16), " PRV-0457 "),
            "Rafael Moura Prado", "NR-06 Uso de EPI", "NR-06", new DateTime(2026, 9, 16));

        Assert.Equal(SituacaoLeituraNumeroCertificado.Lido, l.Situacao);
        Assert.Equal("PRV-0457", l.NumeroLido);
        Assert.True(LeitorNumeroCertificado.Confiavel(l.Situacao, l.NomeConfere, l.CursoConfere, l.DataConfere));
        Assert.Null(l.Mensagem);
    }

    [Fact]
    public void Classificar_NomeOuDataDiferente_PedeAtencao()
    {
        var l = new LeituraNumeroCertificado();
        LeitorNumeroCertificado.Classificar(l, Lido("Diego Teixera", "Uso de EPI - NR 6", new DateTime(2026, 9, 15), "33/2026"),
            "Rafael Moura Prado", "NR-06 Uso de EPI", "NR-06", new DateTime(2026, 9, 16));

        Assert.False(l.NomeConfere);
        Assert.True(l.CursoConfere); // mesma NR, nome do curso escrito diferente
        Assert.False(l.DataConfere);
        Assert.False(LeitorNumeroCertificado.Confiavel(l.Situacao, l.NomeConfere, l.CursoConfere, l.DataConfere));
        Assert.Contains("Diego Teixera", l.Mensagem);
        Assert.Contains("15/09/2026", l.Mensagem);
    }

    [Fact]
    public void Classificar_SemNumeroNoArquivo_NaoInventa()
    {
        var l = new LeituraNumeroCertificado();
        LeitorNumeroCertificado.Classificar(l, Lido("Rafael Moura Prado", "NR-06", new DateTime(2026, 9, 16), "  "),
            "Rafael Moura Prado", "NR-06 Uso de EPI", "NR-06", new DateTime(2026, 9, 16));

        Assert.Equal(SituacaoLeituraNumeroCertificado.SemNumero, l.Situacao);
        Assert.Null(l.NumeroLido);
    }

    [Fact]
    public async Task Ler_GravaSugestao_SemMexerNoTreinamento()
    {
        var (db, id) = await SemearAsync();
        var ia = new IaFalsa();
        var leitura = await new LeitorNumeroCertificado(db, ia, new ArquivoFalso()).LerAsync(id, default);

        Assert.NotNull(leitura);
        Assert.Equal("PRV-0457", leitura!.NumeroLido);
        Assert.Null((await db.Treinamentos.SingleAsync(t => t.Id == id)).NumeroCertificado);
    }

    [Fact]
    public async Task Ler_TreinamentoComNumeroOuSemArquivo_NaoChamaIa()
    {
        var ia = new IaFalsa();
        var (db1, id1) = await SemearAsync(numero: "JA-TEM");
        var (db2, id2) = await SemearAsync(comArquivo: false);

        Assert.Null(await new LeitorNumeroCertificado(db1, ia, new ArquivoFalso()).LerAsync(id1, default));
        Assert.Null(await new LeitorNumeroCertificado(db2, ia, new ArquivoFalso()).LerAsync(id2, default));
        Assert.Equal(0, ia.Chamadas);
    }

    [Fact]
    public async Task Confirmar_GravaNumeroEQuemConfirmou_NaoSobrescreve()
    {
        var (db, id) = await SemearAsync();
        await new LeitorNumeroCertificado(db, new IaFalsa(), new ArquivoFalso()).LerAsync(id, default);
        var usuario = new CurrentUserService();
        var usuarioId = Guid.NewGuid();
        usuario.DefinirUsuarioId(usuarioId);
        var handler = new ConfirmarNumerosCertificadoCommandHandler(db, usuario);

        var gravados = await handler.Handle(new ConfirmarNumerosCertificadoCommand(new() { new(id, " PRV-0457-B ") }), default);
        var deNovo = await handler.Handle(new ConfirmarNumerosCertificadoCommand(new() { new(id, "OUTRO") }), default);

        Assert.Equal(1, gravados);
        Assert.Equal(0, deNovo);
        Assert.Equal("PRV-0457-B", (await db.Treinamentos.SingleAsync(t => t.Id == id)).NumeroCertificado);
        var l = await db.LeiturasNumeroCertificado.SingleAsync();
        Assert.Equal(SituacaoLeituraNumeroCertificado.Confirmado, l.Situacao);
        Assert.Equal(usuarioId, l.ConfirmadoPorUsuarioId);
    }

    [Fact]
    public async Task Listar_DeixarSemNumero_SaiDosPendentesEVaiParaConcluidos()
    {
        var (db, id) = await SemearAsync();
        var listar = new ListarCertificadosSemNumeroQueryHandler(db);

        var antes = await listar.Handle(new ListarCertificadosSemNumeroQuery(), default);
        var resumoAntes = await new ObterResumoCertificadosSemNumeroQueryHandler(db).Handle(new ObterResumoCertificadosSemNumeroQuery(), default);
        await new DeixarCertificadoSemNumeroCommandHandler(db, new CurrentUserService()).Handle(new DeixarCertificadoSemNumeroCommand(id), default);
        var depois = await listar.Handle(new ListarCertificadosSemNumeroQuery(), default);

        var item = Assert.Single(antes.Pendentes);
        Assert.True(item.AtendeNr6);
        Assert.True(item.TemArquivo);
        Assert.Equal("externo", item.Origem);
        Assert.Equal(new ResumoCertificadosSemNumeroDto(1, 1), resumoAntes);
        Assert.Empty(depois.Pendentes);
        Assert.Equal("deixado-sem-numero", Assert.Single(depois.Concluidos).Leitura!.Situacao);
        Assert.True(depois.ReleituraAutomatica);
    }

    [Fact]
    public async Task Anexar_SemNumero_EnfileiraReleitura_SoQuandoLigada()
    {
        var (db, id) = await SemearAsync(comArquivo: false);
        var fila = new FilaFalsa();
        var handler = new AnexarArquivoCertificadoTreinamentoCommandHandler(db, null, fila);
        var comando = new AnexarArquivoCertificadoTreinamentoCommand(id, "cert.pdf", PdfValido, "application/pdf");

        await handler.Handle(comando, default);
        await new DefinirReleituraAutomaticaCertificadoCommandHandler(db).Handle(new DefinirReleituraAutomaticaCertificadoCommand(false), default);
        await handler.Handle(comando, default);

        Assert.Equal(new[] { id }, fila.Itens);
    }

    [Fact]
    public async Task Anexar_TreinamentoJaComNumero_NaoEnfileira()
    {
        var (db, id) = await SemearAsync(numero: "CERT-1", comArquivo: false);
        var fila = new FilaFalsa();

        await new AnexarArquivoCertificadoTreinamentoCommandHandler(db, null, fila)
            .Handle(new AnexarArquivoCertificadoTreinamentoCommand(id, "cert.pdf", PdfValido, "application/pdf"), default);

        Assert.Empty(fila.Itens);
    }
}
