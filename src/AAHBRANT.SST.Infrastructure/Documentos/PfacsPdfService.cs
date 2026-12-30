using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// PFACS na mesma ordem e com os mesmos textos do formulário InterCement BR-ST-RE-058 V.8 (Anexo I, Parte II,
// p. 605 a 616): cabeçalho repetido em toda página, atividades críticas, anexos e itens 1 a 14. As assinaturas
// saem em linha para assinar à mão (fase 1).
public class PfacsPdfService : IPfacsPdfService
{
    private const string CinzaTitulo = "#BFBFBF";
    private const string CinzaTermo = "#D9D9D9";
    private const int LinhasInteracao = 8;

    private const string Termo =
        "Declaro que recebi treinamento sobre o conteúdo do presente planejamento de atividade crítica significativa, dos perigos e " +
        "riscos, bem como das medidas de controle as quais me comprometo seguir durante a execução das minhas atividades. Declaro, " +
        "também, que estou ciente do meu inegociável Direito de Recusa, que será formalizado se caso no decorrer das atividades, algum " +
        "novo risco seja identificado sem as devidas medidas de controle que garantam a minha segurança e de meus colegas envolvidos e, " +
        "desta forma, solicitar uma reavaliação das condições existentes e, se necessário, parar a realização do trabalho. Estou ciente " +
        "também que o não cumprimento das medidas de controle previstas neste planejamento, acarreta falta grave com aplicação de medidas " +
        "disciplinares, conforme BR-ST-NO-014 – Gestão de Reconhecimento e Consequência.";

    public byte[] Gerar(PfacsDto p) => Document.Create(doc => doc.Page(pagina =>
    {
        PadraoSgi.Pagina(pagina);
        pagina.MarginHorizontal(1.5f, Unit.Centimetre);
        pagina.MarginVertical(1f, Unit.Centimetre);
        pagina.DefaultTextStyle(t => t.FontFamily(PadraoSgi.Fonte).FontSize(9).LineHeight(1.25f));
        pagina.Header().PaddingBottom(10).Element(c => Cabecalho(c, p));
        pagina.Content().Column(coluna =>
        {
            coluna.Spacing(8);
            if (p.Pendencias.Count > 0)
                coluna.Item().Border(1).BorderColor("#C00000").Padding(5).AlignCenter()
                    .Text($"RASCUNHO – faltam {p.Pendencias.Count} item(ns). Não usar para liberar a atividade.").Bold().FontColor("#C00000");
            AtividadesEAnexos(coluna, p);
            Pessoas(coluna, p.Conteudo);
            Etapas(coluna, p.Conteudo);
            Recursos(coluna, p.Conteudo);
            Assinaturas(coluna, p.Conteudo);
        });
        pagina.Footer().PaddingTop(6).BorderTop(0.5f).BorderColor(PadraoSgi.CinzaLinha).PaddingTop(3).DefaultTextStyle(t => t.FontSize(7).FontColor(Colors.Grey.Darken2)).Row(l =>
        {
            l.RelativeItem().Text($"{p.Numero} · Obra {p.ObraNome}");
            l.RelativeItem().AlignRight().Text($"Emitido pelo G-SST em {HorarioBrasilia.Agora:dd/MM/yyyy HH:mm}");
        });
    })).GeneratePdf();

    private static void Cabecalho(IContainer container, PfacsDto p) => container.Border(0.75f).Table(t =>
    {
        t.ColumnsDefinition(c => { for (var i = 0; i < 12; i++) c.RelativeColumn(); });
        IContainer C(uint span) => t.Cell().ColumnSpan(span).Border(0.5f).Padding(4);
        void Campo(uint span, string rotulo, string? valor) => C(span).Column(c =>
        {
            c.Item().Text(rotulo).FontSize(7).Bold();
            c.Item().Text(string.IsNullOrWhiteSpace(valor) ? " " : valor.ToUpperInvariant()).FontSize(8.5f);
        });

        C(3).AlignMiddle().AlignCenter().Element(c => { if (PadraoSgi.LogoAahbrant.Value is { } logo) c.MaxHeight(28).Image(logo).FitArea(); });
        C(6).AlignMiddle().AlignCenter().Text("PFACS - PLANEJAMENTO FORMAL DE ATIVIDADE CRÍTICA SIGNIFICATIVA").FontSize(10.5f).Bold().AlignCenter();
        C(3).Column(c =>
        {
            c.Item().Text("BR-ST-RE-058 – V.8").FontSize(8);
            c.Item().Text(x => { x.DefaultTextStyle(s => s.FontSize(8)); x.Span("Página: "); x.CurrentPageNumber(); x.Span("/"); x.TotalPages(); });
        });
        Campo(4, "UNIDADE:", p.ObraNome);
        Campo(5, "EMPRESA CONTRATADA:", p.Conteudo.EmpresaContratada);
        Campo(3, "REV:", p.Revisao.ToString("00"));
        Campo(4, "UGB | ÁREA:", p.Area);
        Campo(4, "EQUIPAMENTO:", p.Equipamento);
        Campo(2, "EVENTUAL", p.Rotineira ? "" : "X");
        Campo(2, "ROTINEIRA", p.Rotineira ? "X" : "");
        Campo(12, "Atividade:", p.AtividadeNome);
        Campo(6, "Data de Elaboração:", p.DataElaboracao.ToString("dd/MM/yyyy"));
        Campo(6, "Data de Vencimento:", p.DataVencimento?.ToString("dd/MM/yyyy"));
    });

    private static string SimNao(bool sim) => sim ? "SIM ( X )   NÃO (   )" : "SIM (   )   NÃO ( X )";
    private static IContainer Cel(IContainer c) => c.Border(0.5f).Padding(4).AlignMiddle();
    private static IContainer Cab(IContainer c) => c.Border(0.5f).Background(CinzaTitulo).Padding(4).AlignMiddle().AlignCenter().DefaultTextStyle(t => t.Bold().FontSize(8.5f));
    private static string Ou(string? t) => string.IsNullOrWhiteSpace(t) ? " " : t;

    // Título e conteúdo no mesmo bloco: com menos de 120 pontos livres os dois vão para a página seguinte, sem título solto no rodapé.
    private static void Secao(ColumnDescriptor col, string titulo, Action<ColumnDescriptor> corpo, float minimo = 120, float fonte = 10) =>
        col.Item().EnsureSpace(minimo).Column(c =>
        {
            c.Spacing(6);
            c.Item().PaddingTop(4).Text(titulo).Bold().FontSize(fonte);
            corpo(c);
        });

    private static void Tabela(ColumnDescriptor col, float[] larguras, string[] titulos, IEnumerable<string[]> linhas) => col.Item().Table(t =>
    {
        t.ColumnsDefinition(c => { foreach (var l in larguras) c.RelativeColumn(l); });
        t.Header(h => { foreach (var x in titulos) h.Cell().Element(Cab).Text(x).AlignCenter(); });
        foreach (var linha in linhas) foreach (var x in linha) t.Cell().Element(Cel).ShowEntire().Text(Ou(x));
    });

    private static void Lista(ColumnDescriptor col, string? texto)
    {
        var linhas = (texto ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (linhas.Length == 0) { col.Item().PaddingLeft(12).Text("—"); return; }
        col.Item().PaddingLeft(12).Column(c =>
        {
            c.Spacing(2);
            foreach (var l in linhas) c.Item().Row(r => { r.ConstantItem(10).Text("•"); r.RelativeItem().Text(l); });
        });
    }

    private static void AtividadesEAnexos(ColumnDescriptor col, PfacsDto p)
    {
        col.Item().Text(t =>
        {
            t.Span("Nota Inicial: ").Bold().Italic();
            t.Span("a elaboração deste PFACS, substitui a ART – Análise de Risco da Tarefa, visto que tais riscos e medidas de controle, devem ser contemplados nesse registro.").Italic();
        });
        col.Item().AlignCenter().Text("Assinale com “X” as atividades críticas envolvidas no planejamento");
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c => { c.RelativeColumn(); c.ConstantColumn(125); });
            foreach (var a in p.Atividades)
            {
                t.Cell().Element(Cel).Text(a.Texto).FontSize(8.5f);
                t.Cell().Element(Cel).AlignCenter().Text(SimNao(a.Marcada)).FontSize(8.5f).Bold();
            }
        });

        Secao(col, "Documentos a serem anexados obrigatoriamente:", c1 =>
        {
            var enviados = p.Anexos.Select(a => a.Tipo).ToHashSet();
            (string Grupo, TipoAnexoPfacs[] Tipos)[] grupos =
            [
                ("1. Atividades com acesso por rapel", [TipoAnexoPfacs.AncoragemArt, TipoAnexoPfacs.ControleCordas]),
                ("2. Içamento e movimentação de cargas com uso de equipamento de guindar", [TipoAnexoPfacs.PlanoRigging]),
                ("3. Trabalhos em altura com montagem, desmontagem e uso de andaimes", [TipoAnexoPfacs.ProjetoAndaimeArt]),
                ("4. Demolição (refratamento, torre de ciclone)", [TipoAnexoPfacs.PlanoDemolicaoArt]),
            ];
            foreach (var (grupo, tipos) in grupos)
                c1.Item().ShowEntire().Column(c =>
                {
                    c.Item().Text(grupo).Bold();
                    foreach (var tipo in tipos)
                    {
                        c.Item().PaddingLeft(12).Row(r => { r.RelativeItem().Text(RegrasPfacs.RotuloAnexo(tipo)); r.ConstantItem(125).AlignRight().Text(SimNao(enviados.Contains(tipo))); });
                        foreach (var a in p.Anexos.Where(a => a.Tipo == tipo)) c.Item().PaddingLeft(24).Text($"Arquivo: {a.ArquivoNome}").FontSize(8).Italic();
                    }
                });
            var outros = p.Anexos.Where(a => a.Tipo == TipoAnexoPfacs.Outro).ToList();
            if (outros.Count > 0) c1.Item().Text($"Outros anexos: {string.Join("; ", outros.Select(a => a.ArquivoNome))}");
        });
    }

    private static void Pessoas(ColumnDescriptor col, ConteudoPfacs c)
    {
        col.Item().EnsureSpace(150).Column(c1 =>
        {
            c1.Spacing(6);
            c1.Item().AlignCenter().PaddingTop(6).Text("ETAPAS DO PLANEJAMENTO").Bold().FontSize(10.5f);
            c1.Item().Text("Participantes:").Bold().FontSize(10);
            Tabela(c1, [3, 2], ["NOME", "EMPRESA"], c.Participantes.Select(x => new[] { x.Nome, x.Empresa }));
        });
        Secao(col, "1. Escopo da atividade:", c1 =>
        {
            c1.Item().Text(Ou(c.Escopo)).Justify();
        });
        Secao(col, "2. Recursos Humanos necessários (pessoas):", c1 =>
        {
            c1.Item().Text($"Pessoas: {c.RecursosHumanos.Sum(x => x.Quantidade)}");
            c1.Item().Text(Ou(c.Turnos));
            Tabela(c1, [1, 4, 2, 3, 3], ["ITEM", "CARGO / FUNÇÃO", "Nº DE PROFISSIONAIS", "EMPRESA", "HORÁRIO"],
                c.RecursosHumanos.Select((x, i) => new[] { $"{i + 1:00}", x.Cargo, x.Quantidade.ToString(), x.Empresa, x.Horario }));
        });
        Secao(col, "3. Responsáveis pela atividade:", c1 =>
        {
            Tabela(c1, [1, 4, 3, 3, 2], ["ITEM", "NOME DO RESPONSÁVEL", "CARGO / FUNÇÃO", "EMPRESA", "TURNO"],
                c.Responsaveis.Select((x, i) => new[] { $"{i + 1:00}", x.Nome, x.Cargo, x.Empresa, x.Turno }));
        });
        Secao(col, "4. Necessidades de contratação de terceiros:", c1 =>
        {
            if (c.SemTerceiros) c1.Item().Text("Não haverá contratação de terceiros para esta atividade.");
            else
                Tabela(c1, [1, 4, 3, 4], ["ITEM", "NOME DA EMPRESA CONTRATADA / SUBCONTRATADA", "ESPECIALIDADE", "COMPROVAÇÃO ESPECIALIDADE"],
                    c.Terceiros.Select((x, i) => new[] { $"{i + 1:00}", x.Nome, x.Especialidade, x.Comprovacao }));
        });
    }

    private static void Etapas(ColumnDescriptor col, ConteudoPfacs c)
    {
        static void Riscos(ColumnDescriptor col, List<RiscoPfacs> riscos) =>
            Secao(col, "Identificação dos Perigos/Riscos – Aspectos/Impactos e suas Medidas de Controle", x =>
                Tabela(x, [2, 3], ["PERIGOS/RISCOS", "MEDIDAS DE CONTROLE"], riscos.Select(r => new[] { r.Perigo, r.Medidas })), 90, 9);

        Secao(col, "5. Detalhamento da atividade/Riscos e Controles:", x =>
        {
            x.Item().Text("Premissas básicas:").Bold();
            Lista(x, c.Premissas);
        });
        Riscos(col, c.RiscosPremissas);
        for (var i = 0; i < c.Etapas.Count; i++)
        {
            var e = c.Etapas[i];
            Secao(col, $"{i + 1}ª etapa da atividade: {e.Titulo}", x =>
            {
                Lista(x, e.Passos);
                if (!string.IsNullOrWhiteSpace(e.Nota)) x.Item().PaddingLeft(12).Text($"Nota: {e.Nota}").Italic();
            });
            Riscos(col, e.Riscos);
        }
    }

    private static void Recursos(ColumnDescriptor col, ConteudoPfacs c)
    {
        static void Bloco(ColumnDescriptor col, string titulo, string texto) => Secao(col, titulo, x => Lista(x, texto), 50, 9);
        Secao(col, "6. Ferramentas/equipamentos técnicos a serem utilizados:", c1 =>
        {
            Bloco(c1, "Ferramentas manuais:", c.FerramentasManuais);
            Bloco(c1, "Ferramentas elétricas:", c.FerramentasEletricas);
            Bloco(c1, "Ferramentas, equipamentos especiais e equipamentos móveis:", c.EquipamentosEspeciais);
        });
        Secao(col, "7. Equipamentos de resgate, EPC, EPI:", c1 =>
        {
            Bloco(c1, "Equipamentos de Resgate:", c.EquipamentosResgate);
            Bloco(c1, "EPC’s:", c.Epcs);
            Bloco(c1, "EPI’s:", c.Epis);
        });
        Secao(col, "8. Relacionar normas e procedimentos de SST:", c1 =>
        {
            Lista(c1, c.Normas);
        });
        Secao(col, "9. Plano de emergência específico:", c1 =>
        {
            c1.Item().Text(Ou(c.PlanoEmergencia)).Justify();
        });
        Secao(col, "10. Indicação dos momentos em que cada liderança deve estar presente na frente de serviço:", c1 =>
        {
            Tabela(c1, [1, 4, 4, 2, 3], ["ITEM", "MOMENTOS", "NOME DA(S) LIDERANÇA(S) RESPONSÁVEL(IS) PRESENTE", "FREQUÊNCIA", "ASSINATURA DA VISITA"],
                c.Liderancas.Select((x, i) => new[] { $"{i + 1:00}", x.Momento, x.Nomes, x.Frequencia, "" }));
            c1.Item().Text("Nota: Frequência: pode ser definida como: (Tempo integral | Horária | Diária | Semanal)").FontSize(8);
        });
        Secao(col, "11. Comentários Adicionais:", c1 =>
        {
            c1.Item().Text(string.IsNullOrWhiteSpace(c.Comentarios) ? "Sem comentários adicionais." : c.Comentarios).Justify();
        });
    }

    private static void Assinaturas(ColumnDescriptor col, ConteudoPfacs c)
    {
        static void Linha(ColumnDescriptor col, AssinantePfacs a, string papel) => col.Item().ShowEntire().PaddingTop(26).AlignCenter().Width(300).Column(x =>
        {
            x.Item().BorderTop(0.75f).PaddingTop(3).AlignCenter().Text(string.IsNullOrWhiteSpace(a.Nome) ? "Nome e cargo" : $"{a.Nome} – {a.Cargo}");
            x.Item().AlignCenter().Text(papel).Italic().FontSize(8);
        });

        Secao(col, "12. Aprovações / Liberações:", c1 =>
        {
            Linha(c1, c.Elaborador, "Responsável pela elaboração (Contratada)");
            Linha(c1, c.Aprovador, "Responsável pela aprovação (Contratada)");
            Linha(c1, c.AprovadorSst, "Responsável pela aprovação – SST (Contratada)");
        });
        Secao(col, "13. Ciência InterCement:", c1 =>
        {
            Linha(c1, c.CienciaArea, "Profissional InterCement (Gerente e/ou Coordenador da área)");
            Linha(c1, c.CienciaSst, "Responsável SST InterCement");
        });
        Secao(col, "14. Termo de Compromisso:", c1 =>
        {
            c1.Item().ShowEntire().Border(0.5f).Background(CinzaTermo).Padding(6).Column(x =>
            {
                x.Item().AlignCenter().PaddingBottom(4).Text("Executantes da Atividade após Treinamento:");
                x.Item().Text(Termo).Justify();
            });
            Tabela(c1, [4, 3, 4], ["Nome", "Área/Empresa", "Assinatura"], c.Executantes.Select(x => new[] { x.Nome, x.AreaEmpresa, "\n" }));
            for (var i = 0; i < LinhasInteracao; i++)
                c1.Item().ShowEntire().Table(t =>
                {
                    t.ColumnsDefinition(x => { x.RelativeColumn(2); x.RelativeColumn(3); });
                    t.Cell().Element(Cel).MinHeight(38).AlignTop().Text("Data e Hora interação liderança ou SST:").FontSize(8);
                    t.Cell().Element(Cel).MinHeight(38).AlignTop().Text("Assinatura e Considerações feitas:").FontSize(8);
                });
        }, 200);
    }
}
