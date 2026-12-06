using AAHBRANT.SST.Application.Aprs;
using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Reproduz o layout do formulário "APR – ANÁLISE PRELIMINAR DE RISCO | REV.02" (planilha do
// usuário, 2026-08-29): cabeçalho, envolvidos/equipe exposta, tabela de etapas/riscos (com risco
// inicial e residual coloridos exatamente como a formatação condicional da planilha), textos fixos
// de recomendações/paralisação, e as duas assinaturas formais do rodapé. Paisagem (A4) por causa das
// 13 colunas da tabela principal — a planilha original também é mais larga que alta.
public class AprPdfService : IAprPdfService
{
    private const string CorMarca = "#670000";
    private const string CorCritico = "#C00000";
    private const string CorAlto = "#F4B183";
    private const string CorModerado = "#FFD966";
    private const string CorBaixo = "#A9D18E";

    // "RECOMENDAÇÕES" e "PARALISAÇÃO" — texto fixo, idêntico ao rodapé do formulário original.
    private const string TextoRecomendacoes =
        "RECOMENDAÇÕES: realizar DDS/ciência da APR antes do início; verificar EPIs/EPCs, condições do local, " +
        "máquinas/equipamentos e interferências. Revisar a APR quando houver mudança de atividade/processo/condição, " +
        "acidente/incidente relevante, novo perigo ou ineficácia das medidas.";

    private const string TextoParalisacao =
        "PARALISAÇÃO: Ao identificar risco grave e iminente ou risco não previsto, interromper a atividade e comunicar " +
        "imediatamente à liderança. A retomada somente ocorrerá após avaliação e implementação das medidas necessárias.";

    public byte[] Gerar(AprPdfModelo modelo)
    {
        var documento = Document.Create(container =>
        {
            container.Page(pagina =>
            {
                PadraoSgi.Pagina(pagina, paisagem: true);
                pagina.DefaultTextStyle(estilo => estilo.FontFamily(PadraoSgi.Fonte).FontSize(8));

                pagina.Header().Column(coluna =>
                    CabecalhoDocumentoPadrao.Desenhar(coluna, "APR – Análise Preliminar de Risco", modelo.ObraNome, modelo.ObraLogoConteudo,
                        MontarLinhasCabecalhoDireita(modelo), MontarLinhasCabecalhoEsquerda(modelo), codigo: modelo.NumeroApr, revisao: 2));

                pagina.Content().PaddingVertical(10).Column(coluna =>
                {
                    coluna.Spacing(7);

                    coluna.Item().Element(c => SecaoEnvolvidos(c, modelo));
                    coluna.Item().Element(c => SecaoRiscos(c, modelo));
                    coluna.Item().Text(TextoRecomendacoes).FontSize(7);
                    coluna.Item().Text(TextoParalisacao).FontSize(7).Bold();
                    coluna.Item().Element(c => SecaoAssinaturas(c, modelo));
                    coluna.Item().Element(SecaoMatrizCriterios);
                });

                pagina.Footer().Column(coluna => RodapeDocumentoPadrao.Desenhar(
                    coluna, "APR", modelo.NumeroApr, null, modelo.ConteudoHash, modelo.UrlValidacaoPublica, modelo.QrCodePng, modelo.TemAssinatura));
            });

            // 05/11: certificado de assinaturas no fim (evidências de cada assinatura biométrica).
            if (modelo.Certificado is { } certificado)
                CertificadoAssinaturasPdf.Adicionar(container, certificado);
        });

        return documento.GeneratePdf();
    }

    // OBRA/CONTRATO, ATIVIDADE, MÁQUINAS/EQUIP. (esquerda) e Nº APR, DATA ELAB., LOCAL/FRENTE,
    // PGR/PROCEDIMENTO REF. (direita) saíram do corpo do documento e subiram pro cabeçalho
    // (CabecalhoDocumentoPadrao) — pedido do usuário, 04/09. O corpo agora começa direto em
    // ENVOLVIDOS NA ATIVIDADE.
    private static IReadOnlyList<string> MontarLinhasCabecalhoEsquerda(AprPdfModelo modelo) => new[]
    {
        $"Obra / Contrato: {modelo.ObraNome ?? "não informado"}",
        $"Atividade: {modelo.AtividadeNome}",
        $"Máquinas / Equip.: {modelo.MaquinasEquipamentos ?? "-"}",
    };

    private static IReadOnlyList<string> MontarLinhasCabecalhoDireita(AprPdfModelo modelo)
    {
        var linhas = new List<string>();
        if (modelo.NumeroApr is not null) linhas.Add($"Nº APR: {modelo.NumeroApr}");
        linhas.Add($"Data Elab.: {modelo.Data:dd/MM/yyyy}");
        linhas.Add($"Local / Frente: {modelo.Local}");
        linhas.Add($"PGR / Procedimento Ref.: {modelo.PgrReferencia ?? "-"}");
        return linhas;
    }

    private static void SecaoEnvolvidos(IContainer container, AprPdfModelo modelo)
    {
        container.Column(coluna =>
        {
            coluna.Item().Background(CorMarca).Padding(3).Text("ENVOLVIDOS NA ATIVIDADE / EQUIPE EXPOSTA")
                .FontColor(Colors.White).Bold().FontSize(9);

            if (modelo.Envolvidos.Count == 0)
            {
                coluna.Item().Text("Nenhum envolvido cadastrado.").Italic();
                return;
            }

            coluna.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(1.6f);
                    columns.RelativeColumn(2.2f);
                });
                table.Header(header =>
                {
                    header.Cell().Element(CabecalhoCelula).Text("Nome");
                    header.Cell().Element(CabecalhoCelula).Text("Função · CBO");
                    header.Cell().Element(CabecalhoCelula).Text("Assinatura");
                });
                foreach (var envolvido in modelo.Envolvidos)
                {
                    table.Cell().Element(Celula).Text(envolvido.Nome);
                    table.Cell().Element(Celula).Text(envolvido.Funcao ?? "-");
                    // 05/11: selo da assinatura biométrica; registro antigo por clique sai como "sem biometria".
                    if (envolvido.Selo is not null || !envolvido.Assinou)
                        table.Cell().Element(Celula).Element(c => AssinaturaPdfPadrao.SeloLinha(c, envolvido.AssinadoEm, envolvido.Metodo, envolvido.Selo));
                    else
                        table.Cell().Element(Celula).Column(c =>
                        {
                            c.Item().Text("Ciência registrada (sem biometria)").FontSize(6.5f);
                            if (envolvido.AssinadoEm is { } quando)
                                c.Item().Text($"{HorarioBrasilia.De(quando):dd/MM/yyyy HH:mm}").FontSize(6).FontColor(Colors.Grey.Darken2);
                        });
                }
            });
        });
    }

    private static void SecaoRiscos(IContainer container, AprPdfModelo modelo)
    {
        container.Column(coluna =>
        {
            coluna.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1.6f); // Etapa
                    columns.RelativeColumn(1.6f); // Perigo
                    columns.RelativeColumn(1.8f); // Fonte
                    columns.RelativeColumn(1.8f); // Lesões
                    columns.RelativeColumn(1.4f); // Expostos
                    columns.ConstantColumn(16); // P
                    columns.ConstantColumn(16); // S
                    columns.ConstantColumn(50); // Risco inicial
                    columns.RelativeColumn(2.2f); // Medidas
                    columns.RelativeColumn(1.2f); // Responsável
                    columns.ConstantColumn(20); // P res.
                    columns.ConstantColumn(20); // S res.
                    columns.ConstantColumn(50); // Risco residual
                });

                table.Header(header =>
                {
                    header.Cell().Element(CabecalhoCelula).Text("ETAPA DA ATIVIDADE");
                    header.Cell().Element(CabecalhoCelula).Text("PERIGO / EVENTO PERIGOSO");
                    header.Cell().Element(CabecalhoCelula).Text("FONTE / CIRCUNSTÂNCIA");
                    header.Cell().Element(CabecalhoCelula).Text("POSSÍVEIS LESÕES / AGRAVOS / DANOS");
                    header.Cell().Element(CabecalhoCelula).Text("TRABALHADORES EXPOSTOS");
                    header.Cell().Element(CabecalhoCelula).Text("P");
                    header.Cell().Element(CabecalhoCelula).Text("S");
                    header.Cell().Element(CabecalhoCelula).Text("RISCO INICIAL");
                    header.Cell().Element(CabecalhoCelula).Text("MEDIDAS DE PREVENÇÃO / CONTROLE");
                    header.Cell().Element(CabecalhoCelula).Text("RESPONSÁVEL");
                    header.Cell().Element(CabecalhoCelula).Text("P RES.");
                    header.Cell().Element(CabecalhoCelula).Text("S RES.");
                    header.Cell().Element(CabecalhoCelula).Text("RISCO RESIDUAL");
                });

                foreach (var linha in modelo.Riscos)
                {
                    table.Cell().Element(Celula).Text(linha.Etapa);
                    table.Cell().Element(Celula).Text(linha.PerigoEventoPerigoso);
                    table.Cell().Element(Celula).Text(linha.FonteCircunstancia ?? "-");
                    table.Cell().Element(Celula).Text(linha.PossiveisLesoes ?? "-");
                    table.Cell().Element(Celula).Text(linha.TrabalhadoresExpostos ?? "-");
                    table.Cell().Element(Celula).AlignCenter().Text(linha.ProbabilidadeInicial.ToString());
                    table.Cell().Element(Celula).AlignCenter().Text(linha.SeveridadeInicial.ToString());
                    table.Cell().Element(CelulaNivelRisco(linha.NivelRiscoInicial)).AlignCenter()
                        .Text(RotuloNivelRisco(linha.NivelRiscoInicial)).FontSize(6.5f).Bold();
                    table.Cell().Element(Celula).Text(linha.MedidasPrevencao ?? "-");
                    table.Cell().Element(Celula).Text(linha.Responsavel ?? "-");
                    table.Cell().Element(Celula).AlignCenter().Text(linha.ProbabilidadeResidual.ToString());
                    table.Cell().Element(Celula).AlignCenter().Text(linha.SeveridadeResidual.ToString());
                    table.Cell().Element(CelulaNivelRisco(linha.NivelRiscoResidual)).AlignCenter()
                        .Text(RotuloNivelRisco(linha.NivelRiscoResidual)).FontSize(6.5f).Bold();
                }
            });
        });
    }

    private static void SecaoAssinaturas(IContainer container, AprPdfModelo modelo)
    {
        container.Row(linha =>
        {
            linha.RelativeItem().Element(c => BlocoAssinatura(c, "ELABORAÇÃO / SST / RESPONSÁVEL TÉCNICO", modelo.Elaboracao));
            linha.ConstantItem(16);
            linha.RelativeItem().Element(c => BlocoAssinatura(c, "SUPERVISÃO / ENCARREGADO / ENGENHARIA", modelo.Supervisao));
        });
    }

    private static void BlocoAssinatura(IContainer container, string titulo, AprPdfAssinatura assinatura)
    {
        container.Border(1).BorderColor(Colors.Grey.Lighten1).Padding(6).Column(coluna =>
        {
            coluna.Item().Background(CorMarca).Padding(3).Text(titulo).FontColor(Colors.White).Bold().FontSize(8);
            // Padrão único de assinatura: nome, linha, cargo e a legenda miúda (pedido de 02/10).
            coluna.Item().PaddingTop(2).Element(b => AssinaturaPdfPadrao.Bloco(
                b, null, assinatura.Nome, assinatura.Funcao, assinatura.Data, assinatura.Metodo, assinatura.Hash));
        });
    }

    // As 3 tabelas de legenda (Probabilidade, Severidade, P×S/Classificação/Ação) foram substituídas
    // por uma nota curta de referência — mesmo depois de encolhida ao limite de legibilidade (5pt),
    // a legenda completa ainda não cabia numa APR com várias etapas de risco (pedido do usuário,
    // 05/09: mover pra uma referência curta em vez de continuar reduzindo fonte).
    private static void SecaoMatrizCriterios(IContainer container)
    {
        container.Column(coluna =>
        {
            coluna.Item().PaddingTop(1).Background(CorMarca).Padding(2)
                .Text("CRITÉRIOS DA MATRIZ DE RISCO – APR REV.02").FontColor(Colors.White).Bold().FontSize(8);

            coluna.Item().PaddingTop(2).Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(7));
                t.Span("Risco = Probabilidade (1 a 5, de Rara a Muito provável) × Severidade (1 a 5, de Insignificante a Catastrófica/fatalidade). Faixas: ");
                t.Span("1-4 Baixo").SemiBold();
                t.Span(" (manter controles) · ");
                t.Span("5-9 Moderado").SemiBold();
                t.Span(" (confirmar controles antes/durante) · ");
                t.Span("10-15 Alto").SemiBold();
                t.Span(" (não iniciar sem controles adicionais) · ");
                t.Span("16-25 Crítico").FontColor(CorCritico).SemiBold();
                t.Span(" (não iniciar/continuar até redução). Critérios detalhados de P e S conforme matriz padrão AAHBRANT REV.02.");
            });
        });
    }

    private static IContainer CabecalhoCelula(IContainer container) =>
        container.Background(Colors.Grey.Lighten3).Padding(3).BorderBottom(1).BorderColor(CorMarca).DefaultTextStyle(t => t.FontSize(6.5f).Bold());

    private static IContainer Celula(IContainer container) =>
        container.Padding(3).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).DefaultTextStyle(t => t.FontSize(7));

    // Cores idênticas à formatação condicional da planilha original (dxf 0-3 do arquivo enviado
    // pelo usuário): Crítico #C00000 (texto branco), Alto #F4B183, Moderado #FFD966, Baixo #A9D18E.
    private static Func<IContainer, IContainer> CelulaNivelRisco(NivelRiscoApr nivel)
    {
        var cor = nivel switch
        {
            NivelRiscoApr.Critico => CorCritico,
            NivelRiscoApr.Alto => CorAlto,
            NivelRiscoApr.Moderado => CorModerado,
            _ => CorBaixo,
        };
        var corTexto = nivel == NivelRiscoApr.Critico ? Colors.White : Colors.Black;
        return container => container.Background(cor).Padding(3).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1)
            .DefaultTextStyle(t => t.FontColor(corTexto));
    }

    private static string RotuloNivelRisco(NivelRiscoApr nivel) => nivel switch
    {
        NivelRiscoApr.Baixo => "BAIXO",
        NivelRiscoApr.Moderado => "MODERADO",
        NivelRiscoApr.Alto => "ALTO",
        NivelRiscoApr.Critico => "CRÍTICO",
        _ => nivel.ToString(),
    };
}
