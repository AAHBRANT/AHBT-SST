using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Relatorios;

// Envios agendados (10/12/2026, pedido do usuário): o Administrador liga, desliga e pausa (feriado, recesso) cada envio
// automático pela tela, sem depender de configuração no Azure. Cada envio consulta LiberadoHojeAsync antes de sair.
public static class EnviosAgendados
{
    // Os envios que de fato existem hoje. Boletim semanal e aviso de ocorrência ainda não têm disparo automático.
    public static readonly TipoRelatorio[] Tipos =
    {
        TipoRelatorio.ListaPresencaDds,
        TipoRelatorio.AvisoDocumentosVencidos,
        TipoRelatorio.AuditoriaAssinaturas,
        TipoRelatorio.DocumentoParaAssinar,
    };

    // Envios com hora marcada; o documento para assinar sai na hora em que o documento fica pronto.
    public static bool TemHorario(TipoRelatorio tipo) => tipo != TipoRelatorio.DocumentoParaAssinar;

    public static string Nome(TipoRelatorio tipo) => tipo switch
    {
        TipoRelatorio.ListaPresencaDds => "Lista de presença do DDS",
        TipoRelatorio.AvisoDocumentosVencidos => "Itens vencidos das obras",
        TipoRelatorio.AuditoriaAssinaturas => "Assinaturas pendentes (resumo diário)",
        TipoRelatorio.DocumentoParaAssinar => "Documento para assinar (na hora)",
        _ => tipo.ToString(),
    };

    public static string Descricao(TipoRelatorio tipo) => tipo switch
    {
        TipoRelatorio.ListaPresencaDds => "Imagem com quem participou de cada DDS encerrado, com o PDF da lista.",
        TipoRelatorio.AvisoDocumentosVencidos => "Antigo \"aviso de documentos a renovar\". Um aviso por pessoa com tudo que venceu nas obras dela: ASO, exames, treinamentos, EPI, PGR, PCMSO, extintores, equipamentos e ações de plano. Repete todo dia até regularizar.",
        TipoRelatorio.AuditoriaAssinaturas => "Cobrança diária do que ficou sem assinar depois do aviso na hora. Imagem com os documentos que ainda faltam assinar. Só sai se houver pendência. Cada pessoa recebe só as obras dela.",
        TipoRelatorio.DocumentoParaAssinar => "Não tem hora marcada: sai no momento em que o documento fica pronto para assinar. A mensagem traz o nome do documento e o botão \"Assinar\", que abre direto a tela de assinatura. Cada envio e cada clique ficam na trilha de assinatura.",
        _ => "",
    };

    // Sem linha na tabela: lista e aviso continuam como estavam (ligados). Assinaturas pendentes nasce desligado,
    // porque o modelo do WhatsApp ainda depende da aprovação da Meta.
    public static bool PadraoLigado(TipoRelatorio tipo) => tipo != TipoRelatorio.AuditoriaAssinaturas;

    public const int TodoDia = 127;
    public const int SegundaASexta = 0b0111110;
    public static readonly TimeSpan HorarioPadrao = new(8, 0, 0);

    // Aviso de documentos nasceu de segunda a sexta; os outros, todo dia. Todos às 08:00.
    public static int PadraoDias(TipoRelatorio tipo) => tipo == TipoRelatorio.AvisoDocumentosVencidos ? SegundaASexta : TodoDia;

    public static bool EmPausa(ConfiguracaoEnvioAgendado? c, DateTime hoje) =>
        c?.PausadoAte is { } ate && hoje.Date <= ate.Date && hoje.Date >= (c.PausadoDe?.Date ?? DateTime.MinValue);

    public static RegraEnvio Regra(TipoRelatorio tipo, ConfiguracaoEnvioAgendado? c) => new(
        c?.Ligado ?? PadraoLigado(tipo), c?.Horario ?? HorarioPadrao, c?.DiasSemana ?? PadraoDias(tipo), c,
        (c?.Canais ?? CanaisEnvio.Disponiveis(tipo)) & CanaisEnvio.Disponiveis(tipo), c?.AvisarFalha ?? true,
        c?.Opcoes ?? OpcoesDocumento.Todas);

    public static async Task<RegraEnvio> ObterRegraAsync(IAppDbContext db, TipoRelatorio tipo, CancellationToken ct)
    {
        var c = await db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.Tipo == tipo, ct);
        return Regra(tipo, c);
    }

    // Ligado, fora de pausa e num dia da semana escolhido (sem olhar a hora).
    public static async Task<bool> LiberadoHojeAsync(IAppDbContext db, TipoRelatorio tipo, DateTime hoje, CancellationToken ct) =>
        (await ObterRegraAsync(db, tipo, ct)).RodaNoDia(hoje);
}

public record RegraEnvio(bool Ligado, TimeSpan Horario, int DiasSemana, ConfiguracaoEnvioAgendado? Config,
    int Canais = CanaisEnvio.Todos, bool AvisarFalha = true, int Opcoes = OpcoesDocumento.Todas)
{
    public bool Canal(int canal) => (Canais & canal) != 0;

    public bool RodaNoDia(DateTime dia) =>
        Ligado && (DiasSemana & (1 << (int)dia.DayOfWeek)) != 0 && !EnviosAgendados.EmPausa(Config, dia);

    public bool HoraDeRodar(DateTime agora) => RodaNoDia(agora.Date) && agora.TimeOfDay >= Horario;

    // Próximo envio a partir de agora (até 60 dias à frente); null se desligado.
    public DateTime? Proximo(DateTime agora, bool jaRodouHoje)
    {
        if (!Ligado) return null;
        for (var i = 0; i <= 60; i++)
        {
            var dia = agora.Date.AddDays(i);
            if (i == 0 && jaRodouHoje) continue;
            if (!RodaNoDia(dia)) continue;
            // Hoje, já passou da hora e ainda não rodou: sai na próxima volta do Worker (até 5 minutos).
            return i == 0 && agora.TimeOfDay >= Horario ? agora : dia + Horario;
        }
        return null;
    }
}

public record PessoaEnvioDto(Guid UsuarioId, string Nome, bool WhatsAppOk, string? TelefoneFinal);
public record ObraEnvioDto(Guid? ObraId, string Obra, DateTime? PausadoAte, List<PessoaEnvioDto> Pessoas);
public record EntregaPessoaDto(string Nome, string Status, string? Erro);

public record EnvioAgendadoDto(
    TipoRelatorio Tipo,
    string Nome,
    string Descricao,
    bool Ligado,
    string? Horario,          // "HH:mm"; nulo no documento para assinar
    int? DiasSemana,
    int Canais,
    int CanaisDisponiveis,
    bool AvisarFalha,
    int? Opcoes,
    DateTime? PausadoDe,
    DateTime? PausadoAte,
    bool EmPausaHoje,
    DateTime? ProximoEnvioEm,
    DateTime? UltimaExecucaoEm,
    int? UltimaQuantidade,
    string? AlteradoPorNome,
    DateTime? AlteradoEm,
    bool AguardandoMeta,
    bool PodeTestar,
    List<ObraEnvioDto> Obras,
    List<EntregaPessoaDto> UltimoEnvio);

public record ListarEnviosAgendadosQuery(DateTime? HojeBrasilia = null) : IRequest<List<EnvioAgendadoDto>>;

public class ListarEnviosAgendadosQueryHandler : IRequestHandler<ListarEnviosAgendadosQuery, List<EnvioAgendadoDto>>
{
    private readonly IAppDbContext _db;
    private readonly IWhatsAppService? _whatsapp;
    public ListarEnviosAgendadosQueryHandler(IAppDbContext db, IWhatsAppService? whatsapp = null)
    {
        _db = db;
        _whatsapp = whatsapp;
    }

    public async Task<List<EnvioAgendadoDto>> Handle(ListarEnviosAgendadosQuery request, CancellationToken ct)
    {
        var agora = request.HojeBrasilia ?? FusoBrasilia.Agora();
        var hoje = agora.Date;
        var configs = await _db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var execucoes = await _db.ExecucoesRelatorioAgendado.IgnoreQueryFilters().AsNoTracking()
            .Where(e => EnviosAgendados.Tipos.Contains(e.Tipo))
            .GroupBy(e => e.Tipo)
            .Select(g => g.OrderByDescending(e => e.ExecutadoEm).First())
            .ToListAsync(ct);

        // Quem recebe, por obra: colunas escalares e consultas separadas (o filtro global de Obra/Usuario não derruba a linha).
        var destinatarios = await _db.DestinatariosRelatorio.IgnoreQueryFilters().AsNoTracking().Where(d => d.Ativo).ToListAsync(ct);
        var usuarioIds = destinatarios.Select(d => d.UsuarioId).Distinct().ToList();
        var usuarios = await _db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(u => usuarioIds.Contains(u.Id) && u.Ativo && u.Status == Domain.Enums.StatusUsuario.Ativo)
            .Select(u => new { u.Id, u.Nome, u.WhatsApp, u.ConsentimentoWhatsAppEm })
            .ToDictionaryAsync(u => u.Id, ct);
        var pausas = await _db.PausasEnvioObra.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Ativo && p.PausadoAte >= hoje).ToListAsync(ct);
        var obraIds = destinatarios.Where(d => d.ObraId != null).Select(d => d.ObraId!.Value)
            .Concat(pausas.Select(p => p.ObraId)).Distinct().ToList();
        var obras = await _db.Obras.IgnoreQueryFilters().AsNoTracking()
            .Where(o => obraIds.Contains(o.Id)).Select(o => new { o.Id, o.Nome }).ToDictionaryAsync(o => o.Id, o => o.Nome, ct);

        var ultimos = await UltimoEnvioPorPessoaAsync(ct);
        // Itens vencidos no WhatsApp: "Aguardando a Meta" enquanto o modelo itens_a_regularizar não for aprovado.
        var statusItens = _whatsapp is { Configurado: true } ? await _whatsapp.StatusModeloAsync(ItensARegularizar.Modelo, ct) : null;
        var aguardandoItens = statusItens is not null && statusItens != "APPROVED";

        return EnviosAgendados.Tipos.Select(t =>
        {
            var c = configs.FirstOrDefault(x => x.Tipo == t);
            var ultima = execucoes.FirstOrDefault(e => e.Tipo == t);
            var regra = EnviosAgendados.Regra(t, c);
            var jaRodouHoje = ultima is not null && ultima.Data.Date == hoje;
            var comHora = EnviosAgendados.TemHorario(t);

            var linhas = destinatarios.Where(d => DestinatariosEnvio.Tem(d, t) && usuarios.ContainsKey(d.UsuarioId)).ToList();
            var grupos = new List<ObraEnvioDto>
            {
                new(null, "Todas as obras", null, Pessoas(linhas.Where(d => d.ObraId == null))),
            };
            foreach (var obraId in linhas.Where(d => d.ObraId != null).Select(d => d.ObraId!.Value)
                         .Concat(pausas.Where(p => p.Tipo == t).Select(p => p.ObraId)).Distinct())
            {
                if (!obras.TryGetValue(obraId, out var nome)) continue;
                var pausa = pausas.FirstOrDefault(p => p.Tipo == t && p.ObraId == obraId);
                grupos.Add(new(obraId, nome, pausa?.PausadoAte, Pessoas(linhas.Where(d => d.ObraId == obraId))));
            }
            grupos = grupos.Take(1).Concat(grupos.Skip(1).OrderBy(g => g.Obra)).ToList();

            return new EnvioAgendadoDto(t, EnviosAgendados.Nome(t), EnviosAgendados.Descricao(t), regra.Ligado,
                comHora ? regra.Horario.ToString(@"hh\:mm") : null, comHora ? regra.DiasSemana : null,
                regra.Canais, CanaisEnvio.Disponiveis(t), regra.AvisarFalha,
                t == TipoRelatorio.DocumentoParaAssinar ? regra.Opcoes : null,
                c?.PausadoDe, c?.PausadoAte, EnviosAgendados.EmPausa(c, hoje),
                comHora ? regra.Proximo(agora, jaRodouHoje) : null,
                ultima?.ExecutadoEm, ultima?.RelatoriosGerados, c?.AlteradoPorNome, c?.AlteradoEm,
                t == TipoRelatorio.AuditoriaAssinaturas ? !regra.Ligado
                    : t == TipoRelatorio.AvisoDocumentosVencidos && aguardandoItens,
                t is TipoRelatorio.ListaPresencaDds or TipoRelatorio.AuditoriaAssinaturas or TipoRelatorio.AvisoDocumentosVencidos,
                grupos, ultimos.TryGetValue(t, out var u) ? u : new List<EntregaPessoaDto>());
        }).ToList();

        List<PessoaEnvioDto> Pessoas(IEnumerable<DestinatarioRelatorio> ds) => ds
            .Select(d => usuarios[d.UsuarioId]).DistinctBy(u => u.Id)
            .Select(u => new PessoaEnvioDto(u.Id, u.Nome.Trim(), u.WhatsApp != null && u.ConsentimentoWhatsAppEm != null,
                u.WhatsApp is { Length: >= 4 } w ? w[^4..] : null))
            .OrderBy(p => p.Nome).ToList();
    }

    // Último disparo de cada envio de WhatsApp, pessoa por pessoa, com as confirmações da Meta.
    private async Task<Dictionary<TipoRelatorio, List<EntregaPessoaDto>>> UltimoEnvioPorPessoaAsync(CancellationToken ct)
    {
        var resultado = new Dictionary<TipoRelatorio, List<EntregaPessoaDto>>();
        foreach (var tipo in new[] { TipoRelatorio.ListaPresencaDds, TipoRelatorio.AuditoriaAssinaturas })
        {
            var ultimo = await _db.RelatoriosGerados.IgnoreQueryFilters().AsNoTracking()
                .Where(r => r.Tipo == tipo).OrderByDescending(r => r.GeradoEm).Select(r => (DateTime?)r.GeradoEm).FirstOrDefaultAsync(ct);
            if (ultimo is null) continue;
            var inicio = ultimo.Value.AddHours(-12);
            var envios = await _db.RelatorioEnvios.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.Ativo && e.Canal == CanalEnvioRelatorio.WhatsApp && e.UsuarioId != null
                    && e.RelatorioGerado!.Tipo == tipo && e.RelatorioGerado.GeradoEm >= inicio)
                .Select(e => new { e.UsuarioId, e.Sucesso, e.Erro, e.EntregueEm, e.LidoEm, e.FalhouEm, e.CreatedAtUtc })
                .ToListAsync(ct);
            if (envios.Count == 0) continue;
            var ids = envios.Select(e => e.UsuarioId!.Value).Distinct().ToList();
            var nomes = await _db.Usuarios.IgnoreQueryFilters().AsNoTracking().Where(u => ids.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Nome.Trim(), ct);
            resultado[tipo] = envios.GroupBy(e => e.UsuarioId!.Value).Select(g =>
                {
                    // Uma pessoa recebe uma mensagem por obra: vale o pior resultado.
                    var falha = g.FirstOrDefault(e => !e.Sucesso || e.FalhouEm != null);
                    var status = falha is not null ? "falhou"
                        : g.All(e => e.LidoEm != null) ? "lido"
                        : g.All(e => e.EntregueEm != null) ? "entregue" : "enviado";
                    return new EntregaPessoaDto(nomes.GetValueOrDefault(g.Key, "Usuário"), status, falha?.Erro);
                })
                .OrderBy(e => e.Nome).ToList();
        }

        // Itens a regularizar (11/12/2026): o envio por pessoa fica no rastreio de WhatsApp (clique do botão).
        var ultimoItens = await _db.RastreiosEnvioWhatsApp.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.Ativo && r.EntidadeTipo == ItensARegularizar.EntidadeTipo)
            .OrderByDescending(r => r.EnviadoEm).Select(r => (DateTime?)r.EnviadoEm).FirstOrDefaultAsync(ct);
        if (ultimoItens is { } ui)
        {
            var desde = ui.AddHours(-12);
            var rs = await _db.RastreiosEnvioWhatsApp.IgnoreQueryFilters().AsNoTracking()
                .Where(r => r.Ativo && r.EntidadeTipo == ItensARegularizar.EntidadeTipo && r.EnviadoEm >= desde)
                .Select(r => new { r.DestinatarioNome, r.FalhouEm, r.Erro, r.EntregueEm, r.LidoEm, r.AbriuLinkEm })
                .ToListAsync(ct);
            resultado[TipoRelatorio.AvisoDocumentosVencidos] = rs.Select(r => new EntregaPessoaDto(r.DestinatarioNome,
                    r.FalhouEm != null ? "falhou" : r.AbriuLinkEm != null ? "abriu" : r.LidoEm != null ? "lido" : r.EntregueEm != null ? "entregue" : "enviado",
                    r.FalhouEm != null ? r.Erro : null))
                .OrderBy(e => e.Nome).ToList();
        }
        return resultado;
    }
}

// Liga/desliga e pausa um envio. Pausa sem início começa hoje; sem fim, não há pausa.
// Horario ("HH:mm") e DiasSemana nulos mantêm o que já estava.
// Canais, AvisarFalha e Opcoes nulos também mantêm o que já estava.
public record SalvarEnvioAgendadoCommand(TipoRelatorio Tipo, bool Ligado, DateTime? PausadoDe, DateTime? PausadoAte, string? Nome,
    string? Horario = null, int? DiasSemana = null, int? Canais = null, bool? AvisarFalha = null, int? Opcoes = null) : IRequest<Unit>;

public class SalvarEnvioAgendadoCommandHandler : IRequestHandler<SalvarEnvioAgendadoCommand, Unit>
{
    private readonly IAppDbContext _db;
    public SalvarEnvioAgendadoCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(SalvarEnvioAgendadoCommand r, CancellationToken ct)
    {
        await AplicarAsync(_db, r.Tipo, r.Ligado, r.PausadoDe, r.PausadoAte, r.Nome, ct, r.Horario, r.DiasSemana,
            r.Canais, r.AvisarFalha, r.Opcoes);
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    internal static async Task AplicarAsync(IAppDbContext db, TipoRelatorio tipo, bool ligado, DateTime? de, DateTime? ate,
        string? nome, CancellationToken ct, string? horario = null, int? dias = null,
        int? canais = null, bool? avisarFalha = null, int? opcoes = null)
    {
        if (!EnviosAgendados.Tipos.Contains(tipo))
            throw new InvalidOperationException("Este envio não é agendado.");
        TimeSpan? hora = null;
        if (horario is not null)
        {
            if (!TimeSpan.TryParse(horario, System.Globalization.CultureInfo.InvariantCulture, out var h) || h < TimeSpan.Zero || h >= TimeSpan.FromDays(1))
                throw new InvalidOperationException("Hora inválida. Use o formato 08:00.");
            hora = new TimeSpan(h.Hours, h.Minutes, 0);
        }
        if (dias is not null && (dias.Value & EnviosAgendados.TodoDia) == 0)
            throw new InvalidOperationException("Escolha pelo menos um dia da semana.");
        if (canais is not null && (canais.Value & CanaisEnvio.Disponiveis(tipo)) == 0)
            throw new InvalidOperationException("Escolha pelo menos um canal.");
        if (ate is null) de = null;
        else
        {
            de ??= FusoBrasilia.Agora().Date;
            if (ate.Value.Date < de.Value.Date)
                throw new InvalidOperationException("A data final da pausa não pode ser antes da inicial.");
        }

        var c = await db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Tipo == tipo, ct);
        if (c is null)
        {
            c = new ConfiguracaoEnvioAgendado { Tipo = tipo };
            db.ConfiguracoesEnvioAgendado.Add(c);
        }
        c.Ligado = ligado;
        if (hora is not null) c.Horario = hora;
        if (dias is not null) c.DiasSemana = dias.Value & EnviosAgendados.TodoDia;
        if (canais is not null) c.Canais = canais.Value & CanaisEnvio.Disponiveis(tipo);
        if (avisarFalha is not null) c.AvisarFalha = avisarFalha.Value;
        if (opcoes is not null) c.Opcoes = opcoes.Value & OpcoesDocumento.Todas;
        c.PausadoDe = de?.Date;
        c.PausadoAte = ate?.Date;
        c.AlteradoPorNome = string.IsNullOrWhiteSpace(nome) ? "Administração" : nome.Trim();
        c.AlteradoEm = DateTime.UtcNow;
    }
}

// Recesso ou feriado: a mesma pausa para todos os envios, sem mexer no liga/desliga de cada um.
public record PausarTodosEnviosCommand(DateTime De, DateTime Ate, string? Nome) : IRequest<Unit>;

public class PausarTodosEnviosCommandHandler : IRequestHandler<PausarTodosEnviosCommand, Unit>
{
    private readonly IAppDbContext _db;
    public PausarTodosEnviosCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(PausarTodosEnviosCommand r, CancellationToken ct)
    {
        var configs = await _db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        foreach (var t in EnviosAgendados.Tipos)
        {
            var ligado = configs.FirstOrDefault(c => c.Tipo == t)?.Ligado ?? EnviosAgendados.PadraoLigado(t);
            await SalvarEnvioAgendadoCommandHandler.AplicarAsync(_db, t, ligado, r.De, r.Ate, r.Nome, ct);
        }
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

// Enviar teste (10/12/2026): manda na hora, só para a pessoa escolhida, o último relatório do envio (lista de
// presença) ou a situação de agora (assinaturas pendentes). Não muda destinatários nem entra no histórico de envios.
// Serve para conferir se o WhatsApp de alguém está chegando. Devolve o texto para a tela.
// Itens vencidos das obras (11/12/2026): Canal escolhe WhatsApp ou e-mail (CanaisEnvio); sem canal, e-mail.
public record EnviarTesteEnvioAgendadoCommand(TipoRelatorio Tipo, Guid UsuarioId, int? Canal = null) : IRequest<string>;

public class EnviarTesteEnvioAgendadoCommandHandler : IRequestHandler<EnviarTesteEnvioAgendadoCommand, string>
{
    private readonly IAppDbContext _db;
    private readonly IWhatsAppService _whatsapp;
    private readonly Auditoria.IImagemAuditoriaAssinaturasService _imagemAuditoria;
    private readonly Microsoft.Extensions.Options.IOptions<Auditoria.AuditoriaAssinaturasOpcoes> _auditoria;
    private readonly IEmailService? _email;
    private readonly IEnumerable<Domain.Interfaces.IAlertaOrigemProvider> _providers;

    public EnviarTesteEnvioAgendadoCommandHandler(IAppDbContext db, IWhatsAppService whatsapp,
        Auditoria.IImagemAuditoriaAssinaturasService imagemAuditoria,
        Microsoft.Extensions.Options.IOptions<Auditoria.AuditoriaAssinaturasOpcoes> auditoria,
        IEmailService? email = null, IEnumerable<Domain.Interfaces.IAlertaOrigemProvider>? providers = null)
    {
        _db = db; _whatsapp = whatsapp; _imagemAuditoria = imagemAuditoria; _auditoria = auditoria;
        _email = email; _providers = providers ?? Array.Empty<Domain.Interfaces.IAlertaOrigemProvider>();
    }

    public async Task<string> Handle(EnviarTesteEnvioAgendadoCommand r, CancellationToken ct)
    {
        if (r.Tipo == TipoRelatorio.AvisoDocumentosVencidos)
            return r.Canal == CanaisEnvio.WhatsApp ? await TestarWhatsAppItensAsync(r.UsuarioId, ct) : await TestarEmailAsync(r.UsuarioId, ct);
        if (r.Tipo is not (TipoRelatorio.ListaPresencaDds or TipoRelatorio.AuditoriaAssinaturas))
            throw new InvalidOperationException("Este envio não tem teste.");
        if (!_whatsapp.Configurado)
            throw new InvalidOperationException("O WhatsApp não está configurado neste ambiente.");

        var u = await _db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == r.UsuarioId && x.Ativo)
            .Select(x => new { x.Nome, x.WhatsApp, x.ConsentimentoWhatsAppEm })
            .FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException("Usuário não encontrado.");
        if (u.WhatsApp is null || u.ConsentimentoWhatsAppEm is null)
            throw new InvalidOperationException($"{u.Nome.Trim()} não tem WhatsApp com autorização LGPD no perfil.");
        var para = $"{u.Nome.Trim()} (****{u.WhatsApp[^4..]})";

        try
        {
            if (r.Tipo == TipoRelatorio.ListaPresencaDds)
            {
                var rel = await _db.RelatoriosGerados.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.Tipo == TipoRelatorio.ListaPresencaDds)
                    .OrderByDescending(x => x.GeradoEm).FirstOrDefaultAsync(ct)
                    ?? throw new InvalidOperationException("Ainda não há lista de presença gerada para enviar.");
                var obra = rel.ObraId is { } oid
                    ? await _db.Obras.IgnoreQueryFilters().Where(o => o.Id == oid).Select(o => o.Nome).FirstOrDefaultAsync(ct) ?? "Obra"
                    : "Todas as obras";
                var imagem = await _whatsapp.EnviarMidiaAsync(rel.Imagem, "image/png", "relatorio.png", ct);
                var data = (rel.PeriodoInicio ?? rel.GeradoEm).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
                await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(u.WhatsApp, PublicadorRelatorioService.ModeloWhatsAppListaPresenca,
                    new[] { obra, data, PublicadorRelatorioService.ResumoParaWhatsApp(rel.Resumo) }, TipoCabecalhoWhatsApp.Imagem, imagem), ct);
                if (rel.Pdf is { Length: > 0 } pdf)
                {
                    var pdfId = await _whatsapp.EnviarMidiaAsync(pdf, "application/pdf", rel.PdfNome ?? "relatorio.pdf", ct);
                    await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(u.WhatsApp, PublicadorRelatorioService.ModeloWhatsAppPdf,
                        new[] { rel.Titulo }, TipoCabecalhoWhatsApp.Documento, pdfId, rel.PdfNome ?? "relatorio.pdf"), ct);
                }
                return $"Teste enviado para {para}: {rel.Titulo}.";
            }

            var hoje = FusoBrasilia.Agora();
            var pendencias = await Auditoria.ConsultarPendenciasAssinatura.ExecutarAsync(_db, hoje.Date, _auditoria.Value.ObrasIgnoradas, ct);
            if (pendencias.Count == 0) return "Nenhuma assinatura pendente agora: não há o que enviar no teste.";
            var dados = new Auditoria.AuditoriaAssinaturasDados(hoje.Date, pendencias, hoje);
            var midia = await _whatsapp.EnviarMidiaAsync(_imagemAuditoria.Gerar(dados), "image/png", $"auditoria-{hoje:yyyy-MM-dd}.png", ct);
            await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(u.WhatsApp, Auditoria.EnviarAuditoriaAssinaturasCommandHandler.Modelo,
                new[] { $"{hoje:dd/MM/yyyy}", $"{dados.Total}", $"{dados.Obras}" }, TipoCabecalhoWhatsApp.Imagem, midia, null, null), ct);
            return $"Teste enviado para {para}: {dados.Total} assinatura(s) pendente(s) em {dados.Obras} obra(s).";
        }
        catch (InvalidOperationException) { throw; }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException($"O WhatsApp recusou o teste para {para}: {ex.Message}");
        }
    }

    // Itens a regularizar no WhatsApp: a mesma mensagem do envio diário, com os itens da pessoa (ou todos, se ela não
    // estiver entre os destinatários). O botão abre a tela sem registrar clique: teste não entra no histórico.
    private async Task<string> TestarWhatsAppItensAsync(Guid usuarioId, CancellationToken ct)
    {
        if (!_whatsapp.Configurado) throw new InvalidOperationException("O WhatsApp não está configurado neste ambiente.");
        var status = await _whatsapp.StatusModeloAsync(ItensARegularizar.Modelo, ct);
        if (status is not null && status != "APPROVED")
            throw new InvalidOperationException("O modelo da mensagem ainda está em análise na Meta. O teste pelo WhatsApp libera quando ela aprovar; por enquanto, use o e-mail.");
        var u = await _db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == usuarioId && x.Ativo).Select(x => new { x.Id, x.Nome, x.WhatsApp, x.ConsentimentoWhatsAppEm })
            .FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException("Usuário não encontrado.");
        if (u.WhatsApp is null || u.ConsentimentoWhatsAppEm is null)
            throw new InvalidOperationException($"{u.Nome.Trim()} não tem WhatsApp com autorização LGPD no perfil.");
        var todos = await EnviarAvisoDocumentosVencidosCommandHandler.ListarItensVencidosAsync(_db, _providers, FusoBrasilia.Agora().Date, ct);
        var porUsuario = await EnviarAvisoDocumentosVencidosCommandHandler.AgruparPorResponsavelAsync(_db, todos, ct);
        var itens = (porUsuario.FirstOrDefault(p => p.Key.Id == u.Id).Value ?? todos).OrderByDescending(d => d.DiasVencido).ToList();
        if (itens.Count == 0) return "Nenhum item a regularizar agora: não há o que enviar no teste.";
        var para = $"{u.Nome.Trim()} (****{u.WhatsApp[^4..]})";
        try
        {
            var cabecalho = await _whatsapp.MidiaCabecalhoAsync(ct);
            await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(u.WhatsApp, ItensARegularizar.Modelo,
                ItensARegularizar.Parametros(u.Nome, itens), TipoCabecalhoWhatsApp.Imagem, cabecalho, null, ItensARegularizar.CaminhoTela), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException($"O WhatsApp recusou o teste para {para}: {ex.Message}");
        }
        return $"Teste enviado pelo WhatsApp para {para}: {itens.Count} item(ns) a regularizar.";
    }

    // Itens vencidos: o e-mail com todos os itens vencidos de agora vai só para a pessoa escolhida.
    private async Task<string> TestarEmailAsync(Guid usuarioId, CancellationToken ct)
    {
        if (_email is null) throw new InvalidOperationException("O e-mail não está configurado neste ambiente.");
        var u = await _db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == usuarioId && x.Ativo).Select(x => new { x.Nome, x.Email })
            .FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException("Usuário não encontrado.");
        if (string.IsNullOrWhiteSpace(u.Email)) throw new InvalidOperationException($"{u.Nome.Trim()} não tem e-mail no cadastro.");
        var itens = (await EnviarAvisoDocumentosVencidosCommandHandler.ListarItensVencidosAsync(_db, _providers, FusoBrasilia.Agora().Date, ct))
            .OrderByDescending(d => d.DiasVencido).ToList();
        if (itens.Count == 0) return "Nenhum item vencido agora: não há o que enviar no teste.";
        try
        {
            await _email.EnviarAsync(u.Email, "[TESTE] " + EnviarAvisoDocumentosVencidosCommandHandler.Assunto(itens),
                EnviarAvisoDocumentosVencidosCommandHandler.MontarHtml(u.Nome, itens), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException($"O e-mail de teste para {u.Nome.Trim()} não saiu: {ex.Message}");
        }
        return $"Teste enviado por e-mail para {u.Nome.Trim()} ({u.Email}): {itens.Count} item(ns) vencido(s).";
    }
}
