using System.Globalization;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Infrastructure.Trabalhadores;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static AAHBRANT.SST.Infrastructure.Documentos.RelatorioImagemEstilo;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Imagem da lista de presença do DDS (Telegram e página Relatórios): cards de presentes/ausentes/duração,
// tabela de ausentes com os DDS seguidos, tabela de presentes com a hora da assinatura em duas metades (os
// primeiros; o resto vai no PDF) e o horário de fechamento. Nomes completos, por decisão do usuário (07/10).
// Com o confronto do ponto (G-RH): painel com rosquinha da presença e barras ponto x DDS, tabelas de quem bateu
// ponto sem DDS, chegou depois, fez o DDS sem ponto (e, se ligado, antes do ponto) e uma nota discreta com a
// posição do ponto. Só nome e matrícula: nunca horário de batida nem motivo de ausência. Sem confronto
// (flag desligada), nada do ponto aparece. Todas as listas de nomes são tabelas no estilo planilha (helper
// Tabela). A altura é contínua: cresce com o conteúdo, sem cortar.
public class ImagemListaPresencaService : IImagemListaPresencaService
{
    private const int MaximoDePresentesNaImagem = 16;
    private const int MaximoDeAusentesNaImagem = 12;
    private const int MaximoPorListaDoPonto = 8;

    // Paleta do confronto: vinho, bege, preto e cinzas da marca (fatias e barras sempre com o número ao lado).
    private const string CinzaMedio = "#8a837c";
    private const string BegeBorda = "#cfca86";
    private const string NeutroFundo = "#f4f2ef";
    private const string Trilho = "#efebe6";

    private static readonly string[] DiasDaSemana = { "domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado" };

    public byte[] Gerar(ListaPresencaDados d)
    {
        return RenderizarPng(pagina =>
        {
            var dia = DiasDaSemana[(int)d.DataDds.DayOfWeek];
            var contexto = string.Create(CultureInfo.InvariantCulture, $"{d.Obra}  ·  {dia}, {d.DataDds:dd/MM/yyyy}")
                + (string.IsNullOrWhiteSpace(d.Tema) ? "" : $"  ·  {d.Tema}");
            pagina.Header().Element(c => Cabecalho(c, "SST  ·  LISTA DE PRESENÇA", "Presença do DDS", contexto));
            pagina.Content().Padding(24).Column(coluna =>
            {
                coluna.Spacing(14);
                coluna.Item().Element(c => Cards(c, d));
                if (d.PrimeiraAssinatura is not null) coluna.Item().Element(c => FaixaDeDuracao(c, d));
                if (d.Confronto is { } confronto) coluna.Item().Element(c => PainelDoPonto(c, d, confronto));
                if (d.Ausentes.Count > 0) coluna.Item().Element(c => Ausentes(c, d));
                if (d.Confronto is { Indisponivel: false } listas) ListasDoPonto(coluna, listas);
                if (d.Presentes.Count > 0) coluna.Item().Element(c => Presentes(c, d));
                if (d.Confronto is { } nota && TextoDaNotaDoPonto(nota) is { } texto)
                    coluna.Item().Text(texto).FontSize(9).FontColor(Cinza).LineHeight(1.3f);
            });
            pagina.Footer().Element(c => Rodape(c, d.GeradoEm));
        });
    }

    // ---- confronto com o ponto ----

    private sealed record ItemGrafico(string Rotulo, int Valor, string Cor, string? CorBorda = null);

    private static void Titulo(IContainer container, string texto) =>
        container.PaddingBottom(6).Text(texto).FontSize(10).Bold().FontColor(Vinho).LetterSpacing(0.08f);

    private static void PainelDoPonto(IContainer container, ListaPresencaDados d, ConfrontoPontoResultado c)
    {
        var fatias = FatiasDaPresenca(d, c);
        container.Column(col =>
        {
            col.Item().Element(x => Titulo(x, c.Indisponivel ? "PRESENÇA DOS CONVOCADOS" : "PONTO DE ENTRADA × DDS"));
            col.Item().Border(1).BorderColor(Linha).Background("#ffffff").CornerRadius(8).Padding(16).Column(painel =>
            {
                painel.Item().Row(linha =>
                {
                    linha.ConstantItem(118).AlignMiddle().Element(x => Rosquinha(x, d.Total, fatias));
                    linha.ConstantItem(18);
                    linha.RelativeItem().AlignMiddle().Column(legenda =>
                    {
                        legenda.Spacing(7);
                        foreach (var f in fatias) legenda.Item().Element(x => ItemDeLegenda(x, f));
                        if (c.Indisponivel)
                            legenda.Item().PaddingTop(6).Element(x => AvisoIndisponivel(x, c));
                    });
                });
                if (c.Indisponivel) return;

                painel.Item().PaddingVertical(14).LineHorizontal(1).LineColor(Linha);
                painel.Item().Element(x => Barras(x, d, c));
            });
        });
    }

    // Fatias somam exatamente o Total (presentes + ausentes deste DDS). Quem bateu ponto sem DDS ou chegou depois
    // e não estava na lista deste DDS não entra na rosquinha (aparece nas barras e na lista).
    private static List<ItemGrafico> FatiasDaPresenca(ListaPresencaDados d, ConfrontoPontoResultado c)
    {
        if (c.Indisponivel || d.NumerosConfronto is null)
            return new()
            {
                new("Presentes", d.QuantidadePresentes, Vinho),
                new("Ausentes", d.Ausentes.Count, Bege, BegeBorda),
            };

        var semDds = Math.Min(d.NumerosConfronto.AusentesComPontoSemDds, d.Ausentes.Count);
        var depois = Math.Min(d.NumerosConfronto.AusentesQueChegaramDepois, d.Ausentes.Count - semDds);
        var fatias = new List<ItemGrafico>
        {
            new("Presentes", d.QuantidadePresentes, Vinho),
            new("Bateu ponto e não fez o DDS", semDds, Tinta),
        };
        if (depois > 0) fatias.Add(new("Chegou depois do DDS", depois, CinzaMedio));
        fatias.Add(new("Demais ausentes", d.Ausentes.Count - semDds - depois, Bege, BegeBorda));
        return fatias;
    }

    private static void Rosquinha(IContainer container, int total, IReadOnlyList<ItemGrafico> fatias)
    {
        var svg = ResumoGraficosFiscalizacao.GerarSvgRosca(
            fatias.Select(f => new ResumoGraficosFiscalizacao.FatiaRosca(f.Rotulo, f.Valor, f.Cor)).ToList());
        container.Width(118).Height(118).Layers(camadas =>
        {
            camadas.Layer().Svg(svg);
            camadas.PrimaryLayer().AlignCenter().AlignMiddle().Column(c =>
            {
                c.Item().AlignCenter().Text(total.ToString(CultureInfo.InvariantCulture)).FontSize(22).Bold().FontColor(Tinta);
                c.Item().AlignCenter().Text("convocados").FontSize(8).FontColor(Cinza);
            });
        });
    }

    private static void ItemDeLegenda(IContainer container, ItemGrafico f)
    {
        container.Row(linha =>
        {
            linha.ConstantItem(11).AlignMiddle().Height(11).Border(f.CorBorda is null ? 0 : 1).BorderColor(f.CorBorda ?? f.Cor)
                .Background(f.Cor).CornerRadius(3);
            linha.RelativeItem().PaddingLeft(8).AlignMiddle().Text(f.Rotulo).FontSize(10.5f).FontColor(Tinta);
            linha.AutoItem().PaddingLeft(10).AlignMiddle().Text(f.Valor.ToString(CultureInfo.InvariantCulture)).FontSize(12).Bold().FontColor(Tinta);
        });
    }

    private static void AvisoIndisponivel(IContainer container, ConfrontoPontoResultado c)
    {
        container.Border(1).BorderColor(Linha).Background(NeutroFundo).CornerRadius(6).PaddingVertical(8).PaddingHorizontal(10).Column(col =>
        {
            col.Item().Text("Confronto com o ponto indisponível").FontSize(10).SemiBold().FontColor(Cinza);
            if (!string.IsNullOrWhiteSpace(c.MotivoIndisponivel))
                col.Item().PaddingTop(2).Text(c.MotivoIndisponivel).FontSize(9).FontColor(Cinza);
        });
    }

    private static void Barras(IContainer container, ListaPresencaDados d, ConfrontoPontoResultado c)
    {
        var barras = new List<ItemGrafico>
        {
            new("Bateram ponto", d.NumerosConfronto?.BateramPonto ?? 0, CinzaMedio),
            new("Participaram do DDS", d.QuantidadePresentes, Vinho),
            new("Bateu ponto sem DDS", c.BateuPontoSemDds.Count, Tinta),
            new("DDS sem ponto", c.DdsSemPonto.Count, Bege, BegeBorda),
        };
        var maximo = Math.Max(1, barras.Max(b => b.Valor));
        container.Column(col =>
        {
            col.Spacing(9);
            foreach (var b in barras)
            {
                col.Item().Row(linha =>
                {
                    linha.ConstantItem(140).AlignMiddle().Text(b.Rotulo).FontSize(10.5f).FontColor(Tinta);
                    linha.RelativeItem().AlignMiddle().Height(14).Background(Trilho).CornerRadius(4).Row(trilho =>
                    {
                        if (b.Valor > 0)
                            trilho.RelativeItem(b.Valor).Border(b.CorBorda is null ? 0 : 1).BorderColor(b.CorBorda ?? b.Cor)
                                .Background(b.Cor).CornerRadius(4);
                        if (b.Valor < maximo) trilho.RelativeItem(maximo - b.Valor);
                    });
                    linha.ConstantItem(40).AlignMiddle().AlignRight().Text(b.Valor.ToString(CultureInfo.InvariantCulture))
                        .FontSize(12).Bold().FontColor(Tinta);
                });
            }
        });
    }

    private static void ListasDoPonto(ColumnDescriptor coluna, ConfrontoPontoResultado c)
    {
        if (c.BateuPontoSemDds.Count > 0)
            coluna.Item().Element(x => SecaoEmTabela(x, "BATEU PONTO E NÃO FEZ O DDS", c.BateuPontoSemDds.Count, null,
                ColunasComExtra("Situação", 84),
                c.BateuPontoSemDds.Take(MaximoPorListaDoPonto).Select((l, i) => LinhaDePessoa(i, l.Nome, l.Matricula,
                    l.ForaDaLista ? new CelulaTabela("Fora da lista", Vinho, Negrito: true) : new CelulaTabela("Convocado", Cinza))).ToList(),
                MaisN(c.BateuPontoSemDds.Count, MaximoPorListaDoPonto, "")));
        if (c.ChegouAposDds.Count > 0)
            coluna.Item().Element(x => SecaoDeNomes(x, "CHEGOU DEPOIS DO DDS", "Entrada registrada depois do fim do DDS.", c.ChegouAposDds));
        if (c.DdsSemPonto.Count > 0)
            coluna.Item().Element(x => SecaoDeNomes(x, "FEZ O DDS SEM PONTO REGISTRADO (INCONSISTÊNCIA)",
                "Presença registrada no DDS, sem batida de entrada no ponto do dia.", c.DdsSemPonto));
        if (c.DdsAntesDoPonto.Count > 0)
            coluna.Item().Element(x => SecaoDeNomes(x, "FEZ O DDS ANTES DE BATER O PONTO", null, c.DdsAntesDoPonto));
    }

    private static void SecaoDeNomes(IContainer container, string titulo, string? nota, IReadOnlyList<LinhaConfrontoPonto> itens) =>
        SecaoEmTabela(container, titulo, itens.Count, nota, ColunasBasicas(),
            itens.Take(MaximoPorListaDoPonto).Select((l, i) => LinhaDePessoa(i, l.Nome, l.Matricula)).ToList(),
            MaisN(itens.Count, MaximoPorListaDoPonto, ""));

    // ---- tabelas no estilo planilha (todas as listas de nomes da imagem) ----

    // Grade: cabeçalho vinho com texto branco, linhas zebradas, linhas finas de grade entre todas as células e
    // borda externa arredondada. O nome quebra linha dentro da célula (nunca corta); as células da mesma linha
    // ficam com a mesma altura. "e mais N" é a última linha, mesclada e em itálico.
    private const string Grade = "#e4dfd9";
    private const string GradeExterna = "#d3ccc4";
    private const string GradeNoCabecalho = "#8a2f2f";
    private const string Zebra = "#f7f5f1";
    private const float FonteDaTabela = 10.5f;

    private enum Alinhar { Esquerda, Centro }

    // Largura fixa em pontos ou, se nula, proporcional (o nome). Divisoria = linha mais forte à esquerda da coluna
    // (separa as duas metades da tabela de presentes).
    private sealed record ColunaTabela(string Titulo, float? Largura, Alinhar Alinhamento, bool Divisoria = false);

    private sealed record CelulaTabela(string Texto, string? Cor = null, bool Negrito = false);

    private static readonly ColunaTabela ColunaNumero = new("#", 24, Alinhar.Centro);
    private static readonly ColunaTabela ColunaNome = new("Nome", null, Alinhar.Esquerda);
    private static readonly ColunaTabela ColunaMatricula = new("Matrícula", 66, Alinhar.Centro);

    private static List<ColunaTabela> ColunasBasicas() => new() { ColunaNumero, ColunaNome, ColunaMatricula };

    private static List<ColunaTabela> ColunasComExtra(string titulo, float largura) =>
        new() { ColunaNumero, ColunaNome, ColunaMatricula, new(titulo, largura, Alinhar.Centro) };

    private static CelulaTabela[] LinhaDePessoa(int indice, string nome, string? matricula, params CelulaTabela[] extras) =>
        new[]
        {
            new CelulaTabela((indice + 1).ToString(CultureInfo.InvariantCulture), Cinza),
            new CelulaTabela(nome),
            new CelulaTabela(string.IsNullOrWhiteSpace(matricula) ? "—" : matricula, string.IsNullOrWhiteSpace(matricula) ? Cinza : null),
        }.Concat(extras).ToArray();

    private static string? MaisN(int total, int exibidos, string complemento) =>
        total > exibidos ? $"e mais {total - exibidos}{complemento}" : null;

    private static void SecaoEmTabela(IContainer container, string titulo, int quantidade, string? nota,
        IReadOnlyList<ColunaTabela> colunas, IReadOnlyList<CelulaTabela[]> linhas, string? linhaDoMais)
    {
        container.Column(c =>
        {
            c.Item().Element(x => Titulo(x, string.Create(CultureInfo.InvariantCulture, $"{titulo}  ·  {quantidade}")));
            if (nota is not null)
                c.Item().PaddingBottom(6).Text(nota).FontSize(9.5f).Italic().FontColor(Cinza);
            c.Item().Element(x => Tabela(x, colunas, linhas, linhaDoMais));
        });
    }

    private static void Tabela(IContainer container, IReadOnlyList<ColunaTabela> colunas, IReadOnlyList<CelulaTabela[]> linhas, string? linhaDoMais)
    {
        var ultimaLinha = linhaDoMais is null ? linhas.Count - 1 : linhas.Count;
        container.Border(1).BorderColor(GradeExterna).Background("#ffffff").CornerRadius(6).Table(tabela =>
        {
            tabela.ColumnsDefinition(definicao =>
            {
                foreach (var coluna in colunas)
                    if (coluna.Largura is { } largura) definicao.ConstantColumn(largura);
                    else definicao.RelativeColumn();
            });

            tabela.Header(cabecalho =>
            {
                for (var i = 0; i < colunas.Count; i++)
                {
                    var coluna = colunas[i];
                    var celula = Celula(cabecalho.Cell(), colunas, i, Vinho, GradeNoCabecalho, ultima: false, "#ffffff")
                        .PaddingVertical(7);
                    Alinhado(celula, coluna.Alinhamento).Text(coluna.Titulo).FontSize(9).Bold().FontColor("#ffffff").LetterSpacing(0.03f);
                }
            });

            for (var l = 0; l < linhas.Count; l++)
            {
                var fundo = l % 2 == 0 ? "#ffffff" : Zebra;
                for (var i = 0; i < colunas.Count; i++)
                {
                    var dado = i < linhas[l].Length ? linhas[l][i] : new CelulaTabela("");
                    var celula = Celula(tabela.Cell(), colunas, i, fundo, Grade, ultima: l == ultimaLinha, GradeExterna).PaddingVertical(6);
                    var texto = Alinhado(celula, colunas[i].Alinhamento).Text(dado.Texto).FontSize(FonteDaTabela)
                        .FontColor(dado.Cor ?? Tinta).LineHeight(1.15f);
                    if (dado.Negrito) texto.SemiBold();
                }
            }

            if (linhaDoMais is not null)
                tabela.Cell().ColumnSpan((uint)colunas.Count).Background(linhas.Count % 2 == 0 ? "#ffffff" : Zebra)
                    .PaddingVertical(6).PaddingHorizontal(10).Text(linhaDoMais).FontSize(9.5f).Italic().FontColor(Cinza);
        });
    }

    // Fundo, grade (direita e abaixo, exceto na borda externa) e padding horizontal de uma célula.
    private static IContainer Celula(IContainer celula, IReadOnlyList<ColunaTabela> colunas, int indice, string fundo, string grade,
        bool ultima, string corDaDivisoria)
    {
        var temDireita = indice < colunas.Count - 1 && !colunas[indice + 1].Divisoria;
        var c = celula;
        // A divisória tem cor própria: fica num estilo separado (o PaddingLeft(0) impede que a cor da grade, aplicada
        // logo abaixo, se funda a ela no mesmo elemento).
        if (colunas[indice].Divisoria) c = c.BorderLeft(1.5f).BorderColor(corDaDivisoria).PaddingLeft(0);
        c = c.Background(fundo);
        if (temDireita) c = c.BorderRight(0.75f);
        if (!ultima) c = c.BorderBottom(0.75f);
        // Nome (à esquerda) com mais respiro; colunas centralizadas e estreitas com menos, para o cabeçalho e os
        // números caberem sem quebrar.
        return c.BorderColor(grade).PaddingHorizontal(colunas[indice].Alinhamento == Alinhar.Esquerda ? 8 : 3);
    }

    private static IContainer Alinhado(IContainer celula, Alinhar alinhamento) =>
        alinhamento == Alinhar.Centro ? celula.AlignMiddle().AlignCenter() : celula.AlignMiddle().AlignLeft();

    // "Ponto do G-RH na posição de HH:mm" e as contagens da OBRA que não viram lista. Nulo quando não há o que dizer.
    // As batidas sem cadastro no SST (PontosSemCadastro) são da empresa toda e não entram na imagem de uma obra.
    public static string? TextoDaNotaDoPonto(ConfrontoPontoResultado c)
    {
        var inv = CultureInfo.InvariantCulture;
        var partes = new List<string>();
        if (c.PosicaoEmBrasilia is { } posicao) partes.Add(string.Create(inv, $"Ponto do G-RH na posição de {posicao:HH:mm}"));
        if (!c.Indisponivel)
        {
            if (c.TerceirosSemConfronto > 0)
                partes.Add(string.Create(inv, $"{c.TerceirosSemConfronto} {(c.TerceirosSemConfronto == 1 ? "terceiro/autônomo" : "terceiros/autônomos")} sem confronto"));
            if (c.SemCpfNoCadastro > 0)
                partes.Add(string.Create(inv, $"{c.SemCpfNoCadastro} sem CPF no cadastro do SST"));
            if (c.EntradasEditadas > 0)
                partes.Add(string.Create(inv, $"{c.EntradasEditadas} {(c.EntradasEditadas == 1 ? "entrada editada" : "entradas editadas")} manualmente"));
        }
        return partes.Count == 0 ? null : string.Join("  ·  ", partes);
    }

    private static void Cards(IContainer container, ListaPresencaDados d)
    {
        var percentual = d.Total > 0 ? (int)Math.Round(100.0 * d.QuantidadePresentes / d.Total) : 0;
        container.Row(linha =>
        {
            linha.Spacing(10);
            linha.RelativeItem(1.3f).Background(Vinho).CornerRadius(8).Padding(14).Column(c =>
            {
                c.Item().Text(t =>
                {
                    t.Span($"{d.QuantidadePresentes}").FontSize(34).Bold().FontColor("#ffffff");
                    t.Span($" de {d.Total}").FontSize(14).SemiBold().FontColor("#e8d6d6");
                });
                c.Item().Text($"Presentes ({percentual}%)").FontSize(11).FontColor("#f1e4e4");
            });
            linha.RelativeItem().Border(1).BorderColor(Linha).Background("#ffffff").CornerRadius(8).Padding(14).Column(c =>
            {
                c.Item().Text($"{d.Ausentes.Count}").FontSize(34).Bold();
                c.Item().Text("Ausentes").FontSize(11).FontColor(Cinza);
            });
            linha.RelativeItem().Border(1).BorderColor(Linha).Background("#ffffff").CornerRadius(8).Padding(14).Column(c =>
            {
                if (d.DuracaoMinutos is { } minutos)
                    c.Item().Text(t =>
                    {
                        t.Span(minutos < 60 ? $"{minutos}" : $"{minutos / 60}h{minutos % 60:00}").FontSize(34).Bold();
                        if (minutos < 60) t.Span(" min").FontSize(14).SemiBold().FontColor(Cinza);
                    });
                else
                    c.Item().Text("—").FontSize(34).Bold().FontColor(Cinza);
                c.Item().Text(d.DuracaoMinutos is null ? "Duração indisponível" : "Duração do DDS").FontSize(11).FontColor(Cinza);
            });
        });
    }

    private static void FaixaDeDuracao(IContainer container, ListaPresencaDados d)
    {
        container.Column(c =>
        {
            c.Spacing(8);
            var texto = d.DuracaoMinutos is not null && d.UltimaAssinatura is not null
                ? string.Create(CultureInfo.InvariantCulture, $"1ª assinatura {d.PrimeiraAssinatura:HH:mm}, última {d.UltimaAssinatura:HH:mm}")
                : string.Create(CultureInfo.InvariantCulture, $"Só uma assinatura registrada ({d.PrimeiraAssinatura:HH:mm}): sem como calcular a duração");
            c.Item().Border(1).BorderColor(VerdeBorda).Background(VerdeFundo).CornerRadius(8).PaddingVertical(10).PaddingHorizontal(14)
                .Text(texto).FontSize(12).SemiBold().FontColor(Verde);
            if (d.FechadoEm is { } fechado)
            {
                var ate = d.MinutosAteFechar is { } m ? $" ({FormatarMinutos(m)} até o fechamento)" : "";
                c.Item().Border(1).BorderColor(AtencaoBorda).Background(AtencaoFundo).CornerRadius(8).PaddingVertical(10).PaddingHorizontal(14)
                    .Text(string.Create(CultureInfo.InvariantCulture, $"Fechado às {fechado:HH:mm}{ate}")).FontSize(12).SemiBold().FontColor(AtencaoTexto);
            }
        });
    }

    private static string FormatarMinutos(int m) => m < 60 ? $"{m} min" : $"{m / 60}h{m % 60:00}";

    // "DDS seguidos": quantos DDS seguidos a pessoa faltou contando este (a partir do 2º fica em vinho, negrito).
    private static void Ausentes(IContainer container, ListaPresencaDados d) =>
        SecaoEmTabela(container, "AUSENTES", d.Ausentes.Count, null, ColunasComExtra("DDS seguidos", 84),
            d.Ausentes.Take(MaximoDeAusentesNaImagem).Select((a, i) => LinhaDePessoa(i, a.Nome, a.Matricula,
                a.FaltasSeguidas < 1 ? new CelulaTabela("—", Cinza)
                : new CelulaTabela(a.FaltasSeguidas.ToString(CultureInfo.InvariantCulture), a.FaltasSeguidas >= 2 ? Vinho : null,
                    Negrito: a.FaltasSeguidas >= 2))).ToList(),
            MaisN(d.Ausentes.Count, MaximoDeAusentesNaImagem, " no PDF"));

    // Nomes curtos: uma grade só em duas metades (# | Nome | Matrícula | Assinatura, duas vezes), para não dobrar a
    // altura da imagem (o Telegram reduz fotos muito altas). Leitura por coluna: a metade esquerda tem os primeiros
    // e a direita continua a numeração; as linhas das duas metades ficam sempre alinhadas. Se algum nome não cabe
    // numa linha da meia largura, uma tabela só, de largura total (quebrar nomes em várias linhas ficaria mais alto).
    private const int MaximoDeLetrasNaMetade = 18;

    public static bool PresentesEmDuasMetades(IEnumerable<string> nomesExibidos) =>
        nomesExibidos.All(n => n.Length <= MaximoDeLetrasNaMetade);

    private static void Presentes(IContainer container, ListaPresencaDados d)
    {
        var exibidos = d.Presentes.Take(MaximoDePresentesNaImagem).ToList();
        var maisN = MaisN(d.Presentes.Count, exibidos.Count, " no PDF");
        if (!PresentesEmDuasMetades(exibidos.Select(p => p.Nome)))
        {
            SecaoEmTabela(container, "PRESENTES E HORA DA ASSINATURA", d.Presentes.Count, null, ColunasComExtra("Assinatura", 84),
                exibidos.Select((_, i) => Presente(exibidos, i)).ToList(), maisN);
            return;
        }

        var porMetade = (exibidos.Count + 1) / 2;
        var colunas = new List<ColunaTabela>();
        foreach (var divisoria in new[] { false, true })
            colunas.AddRange(new[]
            {
                ColunaNumero with { Divisoria = divisoria },
                ColunaNome,
                new ColunaTabela("Matrícula", 52, Alinhar.Centro),
                new ColunaTabela("Assinatura", 56, Alinhar.Centro),
            });
        var vazia = new[] { new CelulaTabela(""), new CelulaTabela(""), new CelulaTabela(""), new CelulaTabela("") };
        var linhas = Enumerable.Range(0, porMetade)
            .Select(l => Presente(exibidos, l).Concat(l + porMetade < exibidos.Count ? Presente(exibidos, l + porMetade) : vazia).ToArray())
            .ToList();
        SecaoEmTabela(container, "PRESENTES E HORA DA ASSINATURA", d.Presentes.Count, null, colunas, linhas, maisN);
    }

    private static CelulaTabela[] Presente(IReadOnlyList<PresencaLinha> presentes, int indice)
    {
        var p = presentes[indice];
        return LinhaDePessoa(indice, p.Nome, p.Matricula, p.AssinadoEm is { } quando
            ? new CelulaTabela(quando.ToString("HH:mm", CultureInfo.InvariantCulture), Vinho, Negrito: true)
            : new CelulaTabela("—", Cinza));
    }
}
