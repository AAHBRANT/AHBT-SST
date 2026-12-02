using System.Globalization;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Infrastructure.Trabalhadores;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static AAHBRANT.SST.Infrastructure.Documentos.RelatorioImagemEstilo;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Imagem da lista de presença do DDS (Telegram e página Relatórios): cards de presentes/ausentes/duração,
// ausentes com falta repetida, presentes com a hora da assinatura em duas colunas (os primeiros; o resto
// vai no PDF) e o horário de fechamento. Nomes completos, por decisão do usuário (07/10).
// Com o confronto do ponto (G-RH): painel com rosquinha da presença e barras ponto x DDS, listas de quem bateu
// ponto sem DDS, chegou depois, fez o DDS sem ponto (e, se ligado, antes do ponto) e uma nota discreta com a
// posição do ponto. Só nome e matrícula: nunca horário de batida nem motivo de ausência. Sem confronto
// (flag desligada), a imagem é a mesma de antes. A altura é contínua: cresce com o conteúdo, sem cortar.
public class ImagemListaPresencaService : IImagemListaPresencaService
{
    private const int MaximoDePresentesNaImagem = 16;
    private const int MaximoDeAusentesNaImagem = 12;
    private const int MaximoPorListaDoPonto = 8;

    // Paleta do confronto: vinho, bege, preto e cinzas da marca (fatias e barras sempre com o número ao lado).
    private const string CinzaMedio = "#8a837c";
    private const string BegeBorda = "#cfca86";
    private const string BegeFundo = "#f7f6de";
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
            coluna.Item().Element(x => ListaDoPonto(x, "BATEU PONTO E NÃO FEZ O DDS", null,
                c.BateuPontoSemDds.Select(l => (l.Nome, l.Matricula, l.ForaDaLista ? "fora da lista" : null)).ToList(),
                AlertaFundo, AlertaBorda, Vinho));
        if (c.ChegouAposDds.Count > 0)
            coluna.Item().Element(x => ListaDoPonto(x, "CHEGOU DEPOIS DO DDS", "Entrada registrada depois do fim do DDS.",
                c.ChegouAposDds.Select(l => (l.Nome, l.Matricula, (string?)null)).ToList(),
                BegeFundo, BegeBorda, BegeTexto));
        if (c.DdsSemPonto.Count > 0)
            coluna.Item().Element(x => ListaDoPonto(x, "FEZ O DDS SEM PONTO REGISTRADO (INCONSISTÊNCIA)",
                "Presença registrada no DDS, sem batida de entrada no ponto do dia.",
                c.DdsSemPonto.Select(l => (l.Nome, l.Matricula, (string?)null)).ToList(),
                NeutroFundo, Linha, Tinta));
        if (c.DdsAntesDoPonto.Count > 0)
            coluna.Item().Element(x => ListaDoPonto(x, "FEZ O DDS ANTES DE BATER O PONTO", null,
                c.DdsAntesDoPonto.Select(l => (l.Nome, l.Matricula, (string?)null)).ToList(),
                NeutroFundo, Linha, Tinta));
    }

    // Mesmo desenho da lista de Ausentes: nome à esquerda (quebra linha se for longo, nunca corta) e matrícula à
    // direita; mostra os primeiros e "e mais N".
    private static void ListaDoPonto(IContainer container, string titulo, string? subtitulo,
        IReadOnlyList<(string Nome, string? Matricula, string? Marca)> itens, string fundo, string borda, string corTexto)
    {
        var exibidos = itens.Take(MaximoPorListaDoPonto).ToList();
        container.Column(c =>
        {
            c.Item().Element(x => Titulo(x, $"{titulo}  ·  {itens.Count}"));
            c.Item().Border(1).BorderColor(borda).Background(fundo).CornerRadius(8).Padding(14).Column(lista =>
            {
                lista.Spacing(6);
                if (subtitulo is not null)
                    lista.Item().PaddingBottom(2).Text(subtitulo).FontSize(9.5f).Italic().FontColor(Cinza);
                foreach (var (nome, matricula, marca) in exibidos)
                {
                    lista.Item().Row(linha =>
                    {
                        linha.RelativeItem().Text(nome).FontSize(12).FontColor(corTexto);
                        var detalhe = string.Join("  ·  ", new[] { string.IsNullOrWhiteSpace(matricula) ? null : $"Mat. {matricula}", marca }
                            .Where(p => p is not null));
                        if (detalhe.Length > 0)
                            linha.AutoItem().PaddingLeft(12).Text(detalhe).FontSize(11).FontColor(corTexto);
                    });
                }
                if (itens.Count > exibidos.Count)
                    lista.Item().Text($"e mais {itens.Count - exibidos.Count}").FontSize(10).FontColor(corTexto);
            });
        });
    }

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

    private static void Ausentes(IContainer container, ListaPresencaDados d)
    {
        var exibidos = d.Ausentes.Take(MaximoDeAusentesNaImagem).ToList();
        container.Column(c =>
        {
            c.Item().PaddingBottom(6).Text("AUSENTES").FontSize(10).Bold().FontColor(Vinho).LetterSpacing(0.08f);
            c.Item().Border(1).BorderColor(AlertaBorda).Background(AlertaFundo).CornerRadius(8).Padding(14).Column(lista =>
            {
                lista.Spacing(6);
                foreach (var a in exibidos)
                {
                    lista.Item().Row(linha =>
                    {
                        linha.RelativeItem().Text(a.Nome).FontSize(12).FontColor(Vinho);
                        var detalhe = (string.IsNullOrWhiteSpace(a.Matricula) ? "" : $"Mat. {a.Matricula}")
                            + (a.FaltasSeguidas >= 2 ? $"{(string.IsNullOrWhiteSpace(a.Matricula) ? "" : " · ")}{a.FaltasSeguidas}º DDS seguido" : "");
                        linha.AutoItem().Text(detalhe).FontSize(11).FontColor(Vinho);
                    });
                }
                if (d.Ausentes.Count > exibidos.Count)
                    lista.Item().Text($"e mais {d.Ausentes.Count - exibidos.Count} no PDF").FontSize(10).FontColor(Vinho);
            });
        });
    }

    private static void Presentes(IContainer container, ListaPresencaDados d)
    {
        var exibidos = d.Presentes.Take(MaximoDePresentesNaImagem).ToList();
        container.Column(c =>
        {
            c.Item().PaddingBottom(6).Text("PRESENTES E HORA DA ASSINATURA").FontSize(10).Bold().FontColor(Vinho).LetterSpacing(0.08f);
            c.Item().Border(1).BorderColor(Linha).Background("#ffffff").CornerRadius(8).Padding(14).Column(lista =>
            {
                lista.Spacing(5);
                for (var i = 0; i < exibidos.Count; i += 2)
                {
                    var esquerda = exibidos[i];
                    var direita = i + 1 < exibidos.Count ? exibidos[i + 1] : null;
                    lista.Item().Row(linha =>
                    {
                        linha.Spacing(16);
                        linha.RelativeItem().Element(x => Pessoa(x, esquerda));
                        if (direita is not null) linha.RelativeItem().Element(x => Pessoa(x, direita));
                        else linha.RelativeItem();
                    });
                }
                if (d.Presentes.Count > exibidos.Count)
                    lista.Item().Text($"e mais {d.Presentes.Count - exibidos.Count} no PDF").FontSize(10).FontColor(Cinza);
            });
        });
    }

    private static void Pessoa(IContainer container, PresencaLinha p)
    {
        container.Row(linha =>
        {
            linha.RelativeItem().Text(p.Nome).FontSize(10.5f).ClampLines(1);
            linha.AutoItem().PaddingLeft(6).Text(p.AssinadoEm is { } quando ? quando.ToString("HH:mm", CultureInfo.InvariantCulture) : "—").FontSize(10.5f).Bold().FontColor(Vinho);
        });
    }
}
