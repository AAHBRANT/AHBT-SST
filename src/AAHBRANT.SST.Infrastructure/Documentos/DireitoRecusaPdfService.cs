using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Formulário na ordem e com os textos do BR-ST-RE-028 v.06 (Anexo I, Parte II, p. 512) e placa do Anexo 01 do
// BR-ST-PR-029 (p. 717). As assinaturas saem em linha, para assinar à mão.
public class DireitoRecusaPdfService : IDireitoRecusaPdfService
{
    private const string CinzaTitulo = "#969696";
    private const string Preservado = "Nome preservado (LGPD)";
    private const string Pare = """
        <svg viewBox="0 0 200 200" xmlns="http://www.w3.org/2000/svg"><circle cx="100" cy="100" r="88" fill="#fff"/><g fill="#000"><circle cx="100" cy="52" r="13"/><path d="M80 70h40a8 8 0 0 1 8 8v42h-10V84h-3v72h-13v-40h-4v40H85V84h-3v36H72V78a8 8 0 0 1 8-8z"/></g><g fill="none" stroke="#f00" stroke-width="20"><circle cx="100" cy="100" r="88"/><path d="M38 38l124 124"/></g></svg>
        """;

    public byte[] Formulario(DireitoRecusaDto r, bool preservarNomes) => Document.Create(doc => doc.Page(pagina =>
    {
        PadraoSgi.Pagina(pagina);
        pagina.MarginHorizontal(1.5f, Unit.Centimetre);
        pagina.MarginVertical(1f, Unit.Centimetre);
        pagina.DefaultTextStyle(t => t.FontFamily(PadraoSgi.Fonte).FontSize(9.5f).LineHeight(1.25f));
        pagina.Content().Border(1.25f).Column(c =>
        {
            string Nome(string? n) => preservarNomes ? Preservado : n ?? "";
            c.Item().Padding(8).Row(l =>
            {
                l.ConstantItem(120).AlignMiddle().Element(x => { if (PadraoSgi.LogoAahbrant.Value is { } logo) x.MaxHeight(28).Image(logo).FitArea(); });
                l.RelativeItem().AlignMiddle().Column(x =>
                {
                    x.Item().AlignCenter().Text("DIREITO DE RECUSA").Bold().FontSize(15);
                    if (preservarNomes) x.Item().AlignCenter().Text("Versão para divulgação em DDS e comitês").FontSize(8);
                });
                l.ConstantItem(120).AlignMiddle().Column(x =>
                {
                    x.Item().AlignRight().Text(r.Numero).Bold();
                    x.Item().AlignRight().Text("BR-ST-RE-028 v.06").FontSize(8);
                });
            });
            Linha(c).Row(l => { l.RelativeItem(3).Text(t => Campo(t, "Unidade", r.ObraNome)); l.RelativeItem(2).Text(t => Campo(t, "Data", Data(r.Data))); });
            Linha(c).Text(t => Campo(t, "Empresa", r.Empresa));
            Linha(c).Text(t => Campo(t, "Gestor Imediato | Responsável InterCement", Nome(r.GestorImediato)));
            Linha(c).Text(t => Campo(t, "Nome pessoa que identificou o risco", Nome(r.NomeIdentificou)));
            Linha(c).Text(t => Campo(t, "Número de pessoas envolvidas na atividade", r.PessoasEnvolvidas.ToString()));
            Linha(c).Text(t => Campo(t, "Local ou equipamento", r.Local));
            Linha(c).Element(x => Marcas(x, "Atividade é relacionada a:", ("GP", r.OrigemAtividade == OrigemDireitoRecusa.Gp),
                ("Rotina", r.OrigemAtividade == OrigemDireitoRecusa.Rotina), ("Engenharia", r.OrigemAtividade == OrigemDireitoRecusa.Engenharia)));
            Texto(Linha(c), "Descrição da condição observada:", r.Descricao);
            Linha(c).Column(x =>
            {
                bool Tem(RiscoDireitoRecusa k) => r.Riscos.HasFlag(k);
                x.Spacing(5);
                x.Item().Text("Risco identificado é relacionado a:").Bold();
                x.Item().Element(y => Marcas(y, null, ("Organização e Limpeza", Tem(RiscoDireitoRecusa.OrganizacaoLimpeza)),
                    ("Bloqueio | Energia Zero", Tem(RiscoDireitoRecusa.BloqueioEnergiaZero)), ("Queda de Altura", Tem(RiscoDireitoRecusa.QuedaAltura))));
                x.Item().Row(l =>
                {
                    Caixa(l, "Proteções de partes móveis", Tem(RiscoDireitoRecusa.PartesMoveis));
                    Caixa(l, "Outro:", Tem(RiscoDireitoRecusa.Outro), 4);
                    l.RelativeItem().Text(r.OutroRisco ?? "");
                });
            });

            Bloco(c, "AVALIAÇÃO PELA GESTÃO", "#F2F2F2", x =>
            {
                x.Item().Element(y => SimNao(y, "Risco procede?", r.RiscoProcede));
                x.Item().Element(y => SimNao(y, "Há possibilidade de eliminar ou controlar os riscos?", r.PossivelControlar));
                Texto(x.Item(), "Recomendações:", r.RecomendacoesGestao);
                Assinatura(x, "Assinatura Gerente | Coordenador:", Nome(r.AvaliadorGestao), r.DataAvaliacaoGestao, preservarNomes);
            });
            Bloco(c, "AVALIAÇÃO PELA SEGURANÇA DO TRABALHO", "#EEECE1", x =>
            {
                x.Item().Element(y => SimNao(y, "A ação definida é adequada?", r.AcaoAdequada));
                Texto(x.Item(), "Recomendações | Comentários:", r.ComentariosSst);
                Assinatura(x, "Assinatura Segurança do Trabalho:", Nome(r.AvaliadorSst), r.DataAvaliacaoSst, preservarNomes);
            });
            Bloco(c, "ENCERRAMENTO", "#FFFFFF", x =>
            {
                x.Item().Element(y => SimNao(y, "O risco foi eliminado ou controlado?", r.RiscoEliminado));
                x.Item().Element(y => SimNao(y, "Ainda existe risco para as pessoas que trabalham na área/equipamento?", r.AindaExisteRisco));
                Assinatura(x, "Assinatura do responsável encerramento:", Nome(r.ResponsavelEncerramento), r.DataEncerramento, preservarNomes);
            });
        });
        pagina.Footer().PaddingTop(5).DefaultTextStyle(t => t.FontSize(7).FontColor(Colors.Grey.Darken2)).Row(l =>
        {
            l.RelativeItem().Text(r.Situacao == SituacaoDireitoRecusa.Encerrado ? "Encerrado: retomada autorizada." : "EM ABERTO: atividade parada até o encerramento.");
            l.RelativeItem().AlignRight().Text(t => { t.Span($"Emitido pelo G-SST em {HorarioBrasilia.Agora:dd/MM/yyyy HH:mm} · "); t.CurrentPageNumber(); t.Span("/"); t.TotalPages(); });
        });
    })).GeneratePdf();

    // Cores da placa do Anexo 01 (sinalização de segurança), não da identidade visual.
    public byte[] Placa(DireitoRecusaDto r) => Document.Create(doc => doc.Page(pagina =>
    {
        PadraoSgi.Pagina(pagina, paisagem: true);
        pagina.Margin(0.8f, Unit.Centimetre);
        pagina.DefaultTextStyle(t => t.FontFamily(PadraoSgi.Fonte).FontSize(15).Bold().LineHeight(1.15f));
        pagina.Content().Border(2).Column(c =>
        {
            c.Item().Background("#FF0000").PaddingVertical(4).AlignCenter().Text("ATENÇÃO").FontSize(84).FontColor(Colors.White);
            c.Item().Padding(12).PaddingBottom(8).Background("#FFFF00").PaddingVertical(8).AlignCenter().Text("DIREITO DE RECUSA APLICADO").FontSize(36).FontColor("#FF0000");
            c.Item().PaddingHorizontal(24).PaddingVertical(6).Row(l =>
            {
                l.ConstantItem(130).Height(130).Svg(Pare);
                l.RelativeItem().AlignMiddle().AlignCenter().Text("ACESSO PROIBIDO A ESTE LOCAL\nOU EQUIPAMENTO ATÉ CORREÇÃO.").FontSize(29).AlignCenter();
            });
            c.Item().PaddingHorizontal(28).PaddingTop(8).Column(x =>
            {
                x.Spacing(18);
                x.Item().Element(y => LinhaPlaca(y, "LOCAL OU EQUIPAMENTO:", r.Local));
                x.Item().Element(y => LinhaPlaca(y, "RESPONSÁVEL DA ÁREA:", ""));
                x.Item().Element(y => LinhaPlaca(y, "CONDICIONADA A CORREÇÃO PENDENTE:", ""));
                x.Item().Element(y => Marcas(y, "ORIGEM DO RELATO:", ("GP", r.OrigemAtividade == OrigemDireitoRecusa.Gp),
                    ("ROTINA", r.OrigemAtividade == OrigemDireitoRecusa.Rotina), ("ENGENHARIA", r.OrigemAtividade == OrigemDireitoRecusa.Engenharia)));
            });
        });
        pagina.Footer().PaddingTop(4).Row(l =>
        {
            l.RelativeItem().AlignBottom().Text($"{r.Numero} · Anexo 01 do BR-ST-PR-029").FontSize(8).NormalWeight();
            l.ConstantItem(130).AlignRight().Element(x => { if (PadraoSgi.LogoAahbrant.Value is { } logo) x.Height(24).Image(logo).FitArea(); });
        });
    })).GeneratePdf();

    private static string Data(DateTime? d) => d?.ToString("dd/MM/yyyy") ?? "";
    private static IContainer Linha(ColumnDescriptor c) => c.Item().BorderTop(0.5f).PaddingVertical(5).PaddingHorizontal(6);

    private static void Campo(TextDescriptor t, string rotulo, string? valor) { t.Span($"{rotulo}: ").Bold(); t.Span(valor ?? ""); }

    private static void Texto(IContainer c, string rotulo, string? texto) => c.MinHeight(36).Column(x =>
    {
        x.Item().Text(rotulo).Bold();
        if (!string.IsNullOrWhiteSpace(texto)) x.Item().Text(texto);
    });

    private static void Caixa(RowDescriptor l, string rotulo, bool marcada, float depois = 18)
    {
        l.ConstantItem(16).Height(12).Border(1.25f).AlignCenter().AlignMiddle().Text(marcada ? "X" : "").FontSize(9).Bold().LineHeight(1);
        l.AutoItem().PaddingLeft(5).PaddingRight(depois).Text(rotulo);
    }

    private static void Marcas(IContainer c, string? titulo, params (string Rotulo, bool Marcada)[] opcoes) => c.Row(l =>
    {
        if (titulo is not null) l.AutoItem().PaddingRight(14).Text(titulo).Bold();
        foreach (var (rotulo, marcada) in opcoes) Caixa(l, rotulo, marcada);
    });

    private static void SimNao(IContainer c, string pergunta, bool? resposta) => c.Row(l =>
    {
        l.RelativeItem().Text(pergunta).Bold();
        Caixa(l, "SIM", resposta == true);
        Caixa(l, "NÃO", resposta == false);
    });

    private static void Bloco(ColumnDescriptor c, string titulo, string fundo, Action<ColumnDescriptor> corpo) => c.Item().ShowEntire().Column(b =>
    {
        b.Item().BorderTop(0.5f).BorderBottom(0.5f).Background(CinzaTitulo).PaddingVertical(4).AlignCenter().Text(titulo).Bold().Underline();
        b.Item().Background(fundo).Padding(6).Column(x => { x.Spacing(6); corpo(x); });
    });

    private static void Assinatura(ColumnDescriptor c, string rotulo, string nome, DateTime? data, bool semLinha) => c.Item().PaddingTop(semLinha ? 0 : 10).Row(l =>
    {
        l.AutoItem().PaddingRight(6).Text(rotulo).Bold();
        l.RelativeItem().Column(x =>
        {
            if (!semLinha) x.Item().PaddingTop(11).LineHorizontal(0.5f);
            x.Item().Text(nome).FontSize(8);
        });
        l.ConstantItem(105).AlignRight().Text(t => Campo(t, "Data", data is null ? "__/__/____" : Data(data)));
    });

    private static void LinhaPlaca(IContainer c, string rotulo, string valor) => c.Row(l =>
    {
        l.AutoItem().PaddingRight(6).Text(rotulo);
        l.RelativeItem().BorderBottom(1).Text(valor).NormalWeight().ClampLines(1);
    });
}
