using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Inspecoes;
using AAHBRANT.SST.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Um bloco por achado (Nº, descrição, local, responsável, prazo, status, plano de ação, evidência
// anterior/posterior lado a lado) — mesma informação da planilha "Patrulha de Segurança do
// Trabalho" do usuário (31/08), mas no layout padrão de documentos do sistema.
public class InspecaoPdfService : IInspecaoPdfService
{
    private const string CorMarca = "#670000";

    public byte[] Gerar(InspecaoPdfModelo modelo)
    {
        // Padrão documental SGI (PadraoSgi). Código = protocolo do G-SST até o SGI definir as siglas
        // (TD/Área) do relatório de inspeção; revisão 00 (cada inspeção é um registro único).
        var identificacao = new PadraoSgi.Identificacao(
            Titulo: $"Relatório de Inspeção — {modelo.TipoInspecao}",
            Subtitulo: modelo.ObraNome,
            Codigo: modelo.Protocolo ?? "—",
            Data: modelo.Data,
            Unidade: modelo.ObraNome ?? "não informada",
            AreaResponsavel: "Segurança do Trabalho",
            Revisao: "00");

        var documento = Document.Create(container =>
        {
            container.Page(pagina =>
            {
                PadraoSgi.ConfigurarPagina(pagina);
                pagina.Header().Element(c => PadraoSgi.Cabecalho(c, identificacao));

                pagina.Content().Column(coluna =>
                {
                    coluna.Spacing(6);

                    PadraoSgi.ControleRevisoes(coluna, "00", modelo.Data, "Emissão do relatório de inspeção.", modelo.ResponsavelNome);

                    PadraoSgi.Capitulo(coluna, "1 Identificação da Inspeção");
                    coluna.Item().Element(c => SecaoCabecalho(c, modelo));

                    PadraoSgi.Capitulo(coluna, "2 Resultado da Verificação");
                    var nc = modelo.Itens.Count(i => i.StatusItem == StatusItemChecklist.NaoConforme);
                    static string Qtd(int n, string singular, string plural) => $"{n} {(n == 1 ? singular : plural)}";
                    PadraoSgi.Paragrafo(coluna,
                        $"Foram verificados {modelo.Itens.Count} itens do {modelo.ChecklistNome}, sendo " +
                        $"{Qtd(modelo.Itens.Count(i => i.StatusItem == StatusItemChecklist.Conforme), "conforme", "conformes")}, " +
                        $"{Qtd(nc, "não conforme", "não conformes")} e " +
                        $"{Qtd(modelo.Itens.Count(i => i.StatusItem == StatusItemChecklist.NaoAplicavel), "não aplicável", "não aplicáveis")}. O registro de cada item, com a respectiva evidência, segue abaixo.");
                    if (nc > 0)
                        PadraoSgi.Aviso(coluna, PadraoSgi.TipoAviso.Importante,
                            $"{nc} {(nc == 1 ? "item não conforme deve ser tratado" : "itens não conformes devem ser tratados")} pelo responsável indicado, dentro do prazo definido.");

                    var figura = new int[1];
                    string? secaoAnterior = null;
                    var subcap = 0;
                    foreach (var item in modelo.Itens)
                    {
                        if (!string.IsNullOrWhiteSpace(item.Secao) && item.Secao != secaoAnterior)
                            PadraoSgi.Subcapitulo(coluna, $"2.{++subcap} {item.Secao}");
                        secaoAnterior = item.Secao;

                        coluna.Item().Element(c => SecaoItem(c, item, modelo.EvidenciaUnicaSoNaoConforme, figura));
                    }

                    if (!modelo.VersaoPublica)
                    {
                        PadraoSgi.Capitulo(coluna, "3 Responsável Técnico");
                        coluna.Item().Element(c => SecaoResponsavelTecnico(c, modelo));
                    }
                });

                pagina.Footer().Column(coluna =>
                {
                    if (modelo.VersaoPublica) PadraoSgi.RodapeConsultaPublica(coluna);
                    else PadraoSgi.Rodape(coluna, modelo.ConteudoHash, modelo.UrlValidacaoPublica, modelo.QrCodePng, modelo.TemAssinatura);
                });
            });

            if (modelo.VersaoPublica) return;

            if (modelo.Certificado is { } certificado)
            {
                CertificadoAssinaturasPdf.Adicionar(container, certificado);
            }
            else if (modelo.Assinatura is not null)
            {
                container.Page(pagina =>
                {
                    PadraoSgi.ConfigurarPagina(pagina);
                    pagina.Header().Element(c => PadraoSgi.Cabecalho(c, identificacao));

                    pagina.Content().PaddingVertical(10).Element(c => SecaoAssinaturas(c, modelo.Assinatura));

                    pagina.Footer().Column(coluna => PadraoSgi.Rodape(
                        coluna, modelo.Assinatura.ConteudoHash, modelo.Assinatura.UrlValidacaoPublica, modelo.Assinatura.QrCodePng, temAssinatura: true));
                });
            }
        });

        return documento.GeneratePdf();
    }

    private static void SecaoCabecalho(IContainer container, InspecaoPdfModelo modelo)
    {
        container.Column(coluna =>
        {
            // Tudo numa grade só (pedido de 06/12): as linhas "Rótulo: valor" do veículo (tipo, placa,
            // modelo, subcontratada) viram células da mesma grade do checklist, sem texto solto acima.
            var campos = new List<GradeDocumentoPadrao.Campo>();
            foreach (var linha in modelo.IdentificacaoVeiculo ?? Array.Empty<string>())
            {
                var partes = linha.Split(':', 2);
                campos.Add(partes.Length == 2
                    ? new(partes[0].Trim(), partes[1].Trim(), 2)
                    : new("Identificação", linha.Trim(), 2));
            }
            campos.Add(new("Checklist", $"{modelo.ChecklistNome} (v{modelo.ChecklistVersao})", 2));
            campos.Add(new("Data", modelo.Data.ToString("dd/MM/yyyy"), 1));
            campos.Add(new("Status", modelo.Status, 1));
            campos.Add(new("Responsável", modelo.ResponsavelNome, 4));
            coluna.Item().Element(c => GradeDocumentoPadrao.Desenhar(c, campos));
        });
    }

    private static void SecaoItem(IContainer container, InspecaoPdfItemModelo item, bool evidenciaUnicaSoNaoConforme, int[] figura)
    {
        // ShowEntire: o item (título + fotos) nunca é partido entre duas páginas — antes o título
        // ficava numa página e a foto na seguinte (30/10/2026).
        var (cor, fundo) = CoresStatus(item.StatusItem);
        // Faixa lateral na cor da situação + moldura cinza fina (Row: o QuestPDF usa uma cor só por borda).
        container.ShowEntire().Row(moldura =>
        {
            moldura.ConstantItem(3).Background(cor);
            moldura.RelativeItem().Element(c => CorpoItem(c, item, evidenciaUnicaSoNaoConforme, figura, cor, fundo));
        });
    }

    private static void CorpoItem(IContainer container, InspecaoPdfItemModelo item, bool evidenciaUnicaSoNaoConforme, int[] figura, string cor, string fundo)
    {
        container.BorderTop(0.5f).BorderRight(0.5f).BorderBottom(0.5f).BorderColor(PadraoSgi.CinzaLinha)
            .PaddingVertical(7).PaddingHorizontal(9).DefaultTextStyle(t => t.LineHeight(1.25f)).Column(coluna =>
        {
            coluna.Spacing(5);

            // Cabeçalho do item: número em selo marsala, requisito e selo de situação em tom suave
            // (texto e ponto na cor da situação sobre fundo claro), em vez do bloco chapado colorido.
            coluna.Item().Row(linha =>
            {
                linha.ConstantItem(24).AlignTop().Background(PadraoSgi.Marsala).PaddingVertical(2).AlignCenter()
                    .Text(item.Ordem.ToString("00")).FontSize(9).Bold().FontColor(Colors.White);
                linha.ConstantItem(8);
                linha.RelativeItem().AlignMiddle().Text(item.Descricao).FontSize(10).SemiBold();
                linha.ConstantItem(8);
                linha.AutoItem().AlignTop().Background(fundo).PaddingVertical(2).PaddingHorizontal(7).Text(t =>
                {
                    t.Span("● ").FontColor(cor).FontSize(8);
                    t.Span(RotuloStatus(item.StatusItem, evidenciaUnicaSoNaoConforme)).FontSize(7.5f).Bold().FontColor(cor).LetterSpacing(0.04f);
                });
            });

            // Dados do item numa linha discreta; só o que foi preenchido.
            var dados = new List<(string Rotulo, string Valor)>();
            if (!evidenciaUnicaSoNaoConforme)
            {
                if (!string.IsNullOrWhiteSpace(item.Local)) dados.Add(("Local", item.Local));
                if (!string.IsNullOrWhiteSpace(item.ResponsavelNome)) dados.Add(("Responsável", item.ResponsavelNome));
                if (item.Prazo is { } prazo) dados.Add(("Prazo", prazo.ToString("dd/MM/yyyy")));
            }
            if (dados.Count > 0)
                coluna.Item().PaddingLeft(32).Text(t =>
                {
                    for (var k = 0; k < dados.Count; k++)
                    {
                        if (k > 0) t.Span("   ·   ").FontColor(Colors.Grey.Medium).FontSize(8.5f);
                        t.Span(dados[k].Rotulo + ": ").FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                        t.Span(dados[k].Valor).FontSize(8.5f).SemiBold();
                    }
                });

            void Nota(string rotulo, string? texto)
            {
                if (string.IsNullOrWhiteSpace(texto)) return;
                coluna.Item().PaddingLeft(32).Text(t =>
                {
                    t.Span(rotulo + ": ").FontSize(9).Bold().FontColor(PadraoSgi.Marsala);
                    t.Span(texto).FontSize(9);
                });
            }
            Nota("Observação", item.Observacao);
            if (!evidenciaUnicaSoNaoConforme) Nota("Plano de ação", item.PlanoDeAcao);

            // Fotos: só entram as que existem (nada de quadros "sem foto" ocupando meia página).
            // Regra de 18/11 (PR #385): todo item tem 2 fotos obrigatórias — Foto 1 (FotoConteudo) e
            // Foto 2 (InspecaoItemFotoAdicional, ordem 2). Sem "evidência anterior/posterior" no PDF
            // (pedido de 06/12). A finalização já é bloqueada sem as 2 fotos; inspeções em andamento ou
            // anteriores à regra mostram o espaço da foto faltante como "não registrada".
            coluna.Item().PaddingLeft(32).PaddingTop(2).Row(linha =>
            {
                linha.RelativeItem().Element(c => BlocoEvidencia(c, $"Item {item.Ordem:00} – foto 1", item.FotoAntesConteudo, figura));
                linha.ConstantItem(8);
                linha.RelativeItem().Element(c => BlocoEvidencia(c, $"Item {item.Ordem:00} – foto 2", item.FotoAdicionalConteudo, figura));
            });
        });
    }

    private static (string Cor, string Fundo) CoresStatus(StatusItemChecklist? status) => status switch
    {
        StatusItemChecklist.Conforme => ("#1B6B2F", "#E7F2EA"),
        StatusItemChecklist.NaoConforme => (PadraoSgi.Marsala, "#F6E6E6"),
        StatusItemChecklist.NaoAplicavel => ("#5F5F5F", "#EEEEEE"),
        _ => ("#9A6400", "#FFF3D6"),
    };

    // Figura SGI: imagem, legenda "Figura N – Nome" abaixo e "Fonte: Autor." (registro do próprio inspetor).
    private static void BlocoEvidencia(IContainer container, string titulo, byte[]? foto, int[] figura)
    {
        container.Column(coluna =>
        {
            if (foto is not null)
            {
                coluna.Item().Height(120).Image(RecortarParaPreencherSlot(foto)).FitArea();
                coluna.Item().PaddingTop(2).Text($"Figura {++figura[0]} – {titulo}").FontSize(9).SemiBold();
                coluna.Item().Text("Fonte: Autor.").FontSize(8);
            }
            else
                coluna.Item().Height(70).Border(0.5f).BorderColor(PadraoSgi.CinzaLinha).Background("#FAFAFA")
                    .AlignCenter().AlignMiddle().Text($"{titulo}: não registrada").FontSize(8).Italic().FontColor(Colors.Grey.Darken1);
        });
    }

    // Selo do técnico responsável no fim da inspeção, igual ao do certificado de treinamento (pedido de
    // 30/10): sempre visível; tracejado com "Aguardando assinatura" até o documento ser assinado.
    private static void SecaoResponsavelTecnico(IContainer container, InspecaoPdfModelo modelo)
    {
        var assinatura = modelo.Assinatura?.Signatarios
            .FirstOrDefault(s => string.Equals(s.Nome.Trim(), modelo.ResponsavelNome.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? modelo.Assinatura?.Signatarios.FirstOrDefault();
        var nome = (assinatura?.Nome ?? modelo.ResponsavelNome).ToUpperInvariant();
        var cargo = assinatura?.Funcao ?? "Técnico de Segurança do Trabalho";

        container.ShowEntire().PaddingTop(8).Column(coluna =>
        {
            coluna.Item().PaddingTop(8).AlignCenter().Width(260).Element(c => AssinaturaPdfPadrao.Bloco(
                c, null, nome, $"{cargo} · Responsável pela inspeção", assinatura?.AssinadoEm, assinatura?.MetodoAutenticacao,
                modelo.Assinatura?.ConteudoHash));
        });
    }

    private static void SecaoAssinaturas(IContainer container, InspecaoPdfAssinaturaModelo assinatura)
    {
        container.Column(coluna =>
        {
            coluna.Spacing(10);

            coluna.Item().Text("Assinaturas eletrônicas").FontSize(14).Bold().FontColor(CorMarca);
            coluna.Item().Text($"Documento finalizado em {assinatura.FinalizadoEm:dd/MM/yyyy HH:mm}.").FontSize(10);

            foreach (var signatario in assinatura.Signatarios)
            {
                // Padrão único de assinatura: nome, linha, cargo e a legenda miúda (pedido de 02/10).
                coluna.Item().AlignLeft().Width(260).Element(c => AssinaturaPdfPadrao.Bloco(
                    c, null, signatario.Nome, signatario.Funcao, signatario.AssinadoEm, signatario.MetodoAutenticacao));
            }

            coluna.Item().PaddingTop(6).Text("Validação do documento").FontSize(12).Bold().FontColor(CorMarca);
            coluna.Item().Text(t =>
            {
                t.Span("Hash de integridade (SHA-256): ").SemiBold();
                t.Span(assinatura.ConteudoHash);
            });

            coluna.Item().Row(linha =>
            {
                linha.ConstantItem(90).Image(assinatura.QrCodePng);
                linha.RelativeItem().PaddingLeft(10).Column(info =>
                {
                    info.Spacing(4);
                    info.Item().Text("A autenticidade deste documento pode ser conferida pelo QR Code ou pelo endereço abaixo.");
                    info.Item().Text(assinatura.UrlValidacaoPublica).FontSize(8);
                });
            });
        });
    }

    // Ajusta a foto à proporção do slot (~16:9) SEM recortar: fotos de celular em pé perdiam topo e
    // base no antigo recorte pelo centro, e com isso o carimbo de data, hora e local. Agora a foto
    // entra inteira e o espaço que sobra vira faixa neutra. ImageSharp (100% gerenciado) em vez de
    // SkiaSharp, que puxaria binário nativo por RID no container do Azure.
    private static byte[] RecortarParaPreencherSlot(byte[] foto)
    {
        using var imagem = AAHBRANT.SST.Infrastructure.Imagens.ImagemSegura.Carregar(foto);
        imagem.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new SixLabors.ImageSharp.Size(800, 450), // ~16:9, próximo da proporção real do slot
            Mode = ResizeMode.Pad, // foto inteira: recortar cortava o carimbo de data/local
            PadColor = SixLabors.ImageSharp.Color.ParseHex("F3F2F1"),
        }));

        using var saida = new MemoryStream();
        imagem.Save(saida, new JpegEncoder { Quality = 85 });
        return saida.ToArray();
    }

    // Veículos usam a legenda da planilha (C / NC / NA): Conforme, Não conforme, Não aplicável —
    // "Resolvido/Pendente" só faz sentido nas patrulhas, onde o achado é depois resolvido.
    private static string RotuloStatus(StatusItemChecklist? status, bool legendaVeiculo) => legendaVeiculo
        ? status switch
        {
            StatusItemChecklist.Conforme => "CONFORME",
            StatusItemChecklist.NaoConforme => "NÃO CONFORME",
            StatusItemChecklist.NaoAplicavel => "NÃO APLICÁVEL",
            _ => "NÃO RESPONDIDO",
        }
        : RotuloStatus(status);

    private static string RotuloStatus(StatusItemChecklist? status) => status switch
    {
        StatusItemChecklist.Conforme => "RESOLVIDO",
        StatusItemChecklist.NaoConforme => "PENDENTE",
        StatusItemChecklist.NaoAplicavel => "NÃO APLICÁVEL",
        _ => "NÃO RESPONDIDO",
    };
}
