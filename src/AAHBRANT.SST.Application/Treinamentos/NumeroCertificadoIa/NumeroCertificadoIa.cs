using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Application.Treinamentos.LeituraCertificado;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Treinamentos.NumeroCertificadoIa;

// Releitura com IA dos certificados sem número (mockup aprovado em 18/12/2026,
// docs/mockups/certificados-releitura-ia-2026-12-18.html). Motivo: a cláusula 2 da Ficha de EPI usa o nº do
// certificado de NR-06, e certificado lançado à mão ficava sem número. A IA (a mesma leitura do certificado externo)
// lê o arquivo já anexado e SUGERE o número; nada vai para o treinamento sem o técnico confirmar.

// Fila da releitura automática (certificado anexado a um treinamento sem número). Quem consome é um serviço em
// segundo plano que só roda na Api.
public interface IFilaReleituraCertificado
{
    ValueTask EnfileirarAsync(Guid treinamentoId, CancellationToken ct = default);
}

// Faz uma leitura e grava o resultado (sem tocar no número do treinamento). Usado pelo botão "Ler com IA" e pela
// releitura automática. Não aplica escopo por obra: quem chama já conferiu o acesso.
public class LeitorNumeroCertificado
{
    private readonly IAppDbContext _db;
    private readonly ILeitorCertificadoIa _ia;
    private readonly IProcessadorArquivoCertificado _arquivo;

    public LeitorNumeroCertificado(IAppDbContext db, ILeitorCertificadoIa ia, IProcessadorArquivoCertificado arquivo)
    {
        _db = db;
        _ia = ia;
        _arquivo = arquivo;
    }

    public async Task<LeituraNumeroCertificado?> LerAsync(Guid treinamentoId, CancellationToken ct)
    {
        var t = await _db.Treinamentos
            .Where(x => x.Id == treinamentoId)
            .Select(x => new
            {
                x.NumeroCertificado,
                x.DataRealizacao,
                TrabalhadorNome = x.Trabalhador!.Nome,
                CursoNome = x.CursoTreinamento!.Nome,
                CursoNorma = x.CursoTreinamento.NormaReferencia,
            })
            .FirstOrDefaultAsync(ct);
        // Já tem número: nada a ler (outra pessoa pode ter digitado no meio-tempo).
        if (t is null || !string.IsNullOrWhiteSpace(t.NumeroCertificado)) return null;

        var arquivo = await _db.ArquivosCertificadoTreinamento.AsNoTracking()
            .Where(a => a.TreinamentoId == treinamentoId)
            .Select(a => new { a.Conteudo, a.ContentType })
            .FirstOrDefaultAsync(ct);
        if (arquivo is null) return null;

        var leitura = await _db.LeiturasNumeroCertificado.FirstOrDefaultAsync(l => l.TreinamentoId == treinamentoId, ct);
        if (leitura is null)
        {
            leitura = new LeituraNumeroCertificado { TreinamentoId = treinamentoId };
            _db.LeiturasNumeroCertificado.Add(leitura);
        }
        Limpar(leitura);
        leitura.LidoEmUtc = DateTime.UtcNow;

        try
        {
            var imagem = _arquivo.ImagemParaLeitura(arquivo.Conteudo, arquivo.ContentType);
            var texto = imagem is null ? _arquivo.TextoPdf(arquivo.Conteudo, arquivo.ContentType) : null;
            if (imagem is null && string.IsNullOrWhiteSpace(texto))
            {
                leitura.Situacao = SituacaoLeituraNumeroCertificado.Falhou;
                leitura.Mensagem = "Não foi possível tirar imagem ou texto do arquivo anexado.";
            }
            else
            {
                var lido = await _ia.LerAsync(imagem, texto, new[] { t.CursoNome }, ct);
                Classificar(leitura, lido, t.TrabalhadorNome, t.CursoNome, t.CursoNorma, t.DataRealizacao);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            leitura.Situacao = SituacaoLeituraNumeroCertificado.Falhou;
            leitura.Mensagem = "A IA não conseguiu ler este arquivo agora. Tente de novo mais tarde.";
        }

        await _db.SaveChangesAsync(ct);
        return leitura;
    }

    private static void Limpar(LeituraNumeroCertificado l)
    {
        l.NumeroLido = l.NomeLido = l.CursoLido = l.Mensagem = null;
        l.DataLida = null;
        l.NomeConfere = l.CursoConfere = l.DataConfere = null;
        l.NumeroConfirmado = null;
        l.ConfirmadoPorUsuarioId = null;
        l.ConfirmadoEmUtc = null;
    }

    // Compara o que a IA leu com o cadastro. Dado que não consta no arquivo fica nulo (não conta contra).
    public static void Classificar(LeituraNumeroCertificado l, CertificadoLidoIa lido, string trabalhadorNome,
        string cursoNome, string? cursoNorma, DateTime dataRealizacao)
    {
        l.NomeLido = Cortar(lido.NomeParticipante, 200);
        l.CursoLido = Cortar(lido.Curso, 200);
        l.DataLida = lido.DataRealizacao?.Date;
        l.NumeroLido = Cortar(lido.NumeroCertificado?.Trim(), 100);

        l.NomeConfere = string.IsNullOrWhiteSpace(lido.NomeParticipante)
            ? null
            : LerCertificadoTreinamentoQueryHandler.NomeParecido(trabalhadorNome, lido.NomeParticipante!);

        if (string.IsNullOrWhiteSpace(lido.Curso) && string.IsNullOrWhiteSpace(lido.Norma))
            l.CursoConfere = null;
        else
        {
            var mesmoNome = LerCertificadoTreinamentoQueryHandler.Normalizar(lido.Curso) == LerCertificadoTreinamentoQueryHandler.Normalizar(cursoNome);
            var nrCadastro = LerCertificadoTreinamentoQueryHandler.NumeroNr(cursoNorma) ?? LerCertificadoTreinamentoQueryHandler.NumeroNr(cursoNome);
            var nrLida = LerCertificadoTreinamentoQueryHandler.NumeroNr(lido.Norma) ?? LerCertificadoTreinamentoQueryHandler.NumeroNr(lido.Curso);
            l.CursoConfere = mesmoNome || (nrCadastro is not null && nrCadastro == nrLida);
        }

        l.DataConfere = lido.DataRealizacao is { } d ? d.Date == dataRealizacao.Date : null;

        if (string.IsNullOrWhiteSpace(l.NumeroLido))
        {
            l.Situacao = SituacaoLeituraNumeroCertificado.SemNumero;
            l.NumeroLido = null;
            l.Mensagem = "O arquivo não tem número de certificado impresso.";
            return;
        }

        l.Situacao = SituacaoLeituraNumeroCertificado.Lido;
        var avisos = new List<string>();
        if (l.NomeConfere == false) avisos.Add($"Nome no arquivo: \"{l.NomeLido}\"");
        if (l.CursoConfere == false) avisos.Add($"Curso no arquivo: \"{l.CursoLido ?? lido.Norma}\"");
        if (l.DataConfere == false) avisos.Add($"Data no arquivo: {l.DataLida:dd/MM/yyyy} (cadastro: {dataRealizacao:dd/MM/yyyy})");
        l.Mensagem = avisos.Count == 0 ? null : string.Join(" · ", avisos);
    }

    private static string? Cortar(string? s, int max) => s is null ? null : s.Length <= max ? s : s[..max];

    // Confiável = achou número e nada do que consta no arquivo diverge do cadastro. Só esses entram na confirmação
    // em lote; o nome precisa constar e bater (é o que garante que o certificado é desta pessoa).
    public static bool Confiavel(SituacaoLeituraNumeroCertificado situacao, bool? nome, bool? curso, bool? data)
        => situacao == SituacaoLeituraNumeroCertificado.Lido && nome == true && curso != false && data != false;
}

// ---------- Listagem ----------

public record LeituraNumeroCertificadoDto(
    string Situacao,           // lido | sem-numero | falhou | confirmado | deixado-sem-numero
    bool Confiavel,
    string? NumeroLido,
    string? NomeLido,
    string? CursoLido,
    DateTime? DataLida,
    bool? NomeConfere,
    bool? CursoConfere,
    bool? DataConfere,
    string? Mensagem,
    DateTime LidoEmUtc,
    string? NumeroConfirmado,
    string? ConfirmadoPorNome,
    DateTime? ConfirmadoEmUtc);

public record CertificadoSemNumeroDto(
    Guid TreinamentoId,
    Guid TrabalhadorId,
    string TrabalhadorNome,
    Guid ObraId,
    string ObraNome,
    Guid CursoTreinamentoId,
    string CursoNome,
    bool AtendeNr6,
    DateTime DataRealizacao,
    string Origem,             // turma | externo | lancado-a-mao
    bool TemArquivo,
    string? ArquivoContentType,
    string? ArquivoAnexadoPorNome,
    DateTime? ArquivoAnexadoEmUtc,
    LeituraNumeroCertificadoDto? Leitura);

public record CertificadosSemNumeroDto(
    bool ReleituraAutomatica,
    List<CertificadoSemNumeroDto> Pendentes,
    List<CertificadoSemNumeroDto> Concluidos);

public record ListarCertificadosSemNumeroQuery(Guid? ObraId = null) : IRequest<CertificadosSemNumeroDto>;

public class ListarCertificadosSemNumeroQueryHandler : IRequestHandler<ListarCertificadosSemNumeroQuery, CertificadosSemNumeroDto>
{
    private const int MaximoConcluidos = 200;
    private readonly IAppDbContext _db;

    public ListarCertificadosSemNumeroQueryHandler(IAppDbContext db) => _db = db;

    public async Task<CertificadosSemNumeroDto> Handle(ListarCertificadosSemNumeroQuery request, CancellationToken ct)
    {
        var baseQuery = _db.Treinamentos.NoEscopoDoTrabalhador(_db, t => t.TrabalhadorId)
            .Where(t => t.Trabalhador!.Ativo);
        if (request.ObraId is { } obraId)
            baseQuery = baseQuery.Where(t => t.Trabalhador!.ObraId == obraId);

        var deixados = _db.LeiturasNumeroCertificado
            .Where(l => l.Situacao == SituacaoLeituraNumeroCertificado.DeixadoSemNumero)
            .Select(l => l.TreinamentoId);
        // Ordena antes de projetar: ordenar pelo record projetado não traduz para SQL.
        var pendentes = await Projetar(baseQuery
                .Where(t => t.NumeroCertificado == null || t.NumeroCertificado.Trim() == "")
                .Where(t => !deixados.Contains(t.Id))
                .OrderBy(t => t.Trabalhador!.Nome).ThenBy(t => t.CursoTreinamento!.Nome))
            .ToListAsync(ct);

        var concluidosIds = _db.LeiturasNumeroCertificado
            .Where(l => l.Situacao == SituacaoLeituraNumeroCertificado.Confirmado || l.Situacao == SituacaoLeituraNumeroCertificado.DeixadoSemNumero)
            .OrderByDescending(l => l.ConfirmadoEmUtc)
            .Select(l => l.TreinamentoId)
            .Take(MaximoConcluidos);
        var concluidos = await Projetar(baseQuery.Where(t => concluidosIds.Contains(t.Id))).ToListAsync(ct);

        var todos = pendentes.Concat(concluidos).ToList();
        var ids = todos.Select(x => x.TreinamentoId).ToList();
        var leituras = await _db.LeiturasNumeroCertificado.AsNoTracking()
            .Where(l => ids.Contains(l.TreinamentoId)).ToListAsync(ct);
        var usuarioIds = leituras.Select(l => l.ConfirmadoPorUsuarioId)
            .Concat(todos.Select(x => x.ArquivoCriadoPor))
            .Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();
        var nomes = await _db.Usuarios.IgnoreQueryFilters().Where(u => usuarioIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nome, ct);

        CertificadoSemNumeroDto Dto(Linha x)
        {
            var l = leituras.FirstOrDefault(y => y.TreinamentoId == x.TreinamentoId);
            return new CertificadoSemNumeroDto(
                x.TreinamentoId, x.TrabalhadorId, x.TrabalhadorNome, x.ObraId, x.ObraNome, x.CursoTreinamentoId, x.CursoNome,
                x.AtendeNr6, x.DataRealizacao,
                x.SessaoTreinamentoId is not null ? "turma" : x.Origem == OrigemCertificadoTreinamento.Externo ? "externo" : "lancado-a-mao",
                x.ArquivoContentType is not null, x.ArquivoContentType,
                x.ArquivoCriadoPor is { } a && nomes.TryGetValue(a, out var nomeArq) ? nomeArq : null,
                x.ArquivoCriadoEm,
                l is null ? null : new LeituraNumeroCertificadoDto(
                    Rotulo(l.Situacao), LeitorNumeroCertificado.Confiavel(l.Situacao, l.NomeConfere, l.CursoConfere, l.DataConfere),
                    l.NumeroLido, l.NomeLido, l.CursoLido, l.DataLida, l.NomeConfere, l.CursoConfere, l.DataConfere, l.Mensagem, l.LidoEmUtc,
                    l.NumeroConfirmado,
                    l.ConfirmadoPorUsuarioId is { } u && nomes.TryGetValue(u, out var nome) ? nome : null,
                    l.ConfirmadoEmUtc));
        }

        bool releitura = await _db.ConfiguracoesReleituraCertificado.Select(c => (bool?)c.ReleituraAutomatica).FirstOrDefaultAsync(ct) ?? true;
        return new CertificadosSemNumeroDto(
            releitura,
            pendentes.Select(Dto).ToList(),
            concluidos.Select(Dto).OrderByDescending(d => d.Leitura?.ConfirmadoEmUtc).ToList());
    }

    internal static string Rotulo(SituacaoLeituraNumeroCertificado s) => s switch
    {
        SituacaoLeituraNumeroCertificado.Lido => "lido",
        SituacaoLeituraNumeroCertificado.SemNumero => "sem-numero",
        SituacaoLeituraNumeroCertificado.Confirmado => "confirmado",
        SituacaoLeituraNumeroCertificado.DeixadoSemNumero => "deixado-sem-numero",
        _ => "falhou",
    };

    private sealed record Linha(Guid TreinamentoId, Guid TrabalhadorId, string TrabalhadorNome, Guid ObraId, string ObraNome,
        Guid CursoTreinamentoId, string CursoNome, bool AtendeNr6, DateTime DataRealizacao, Guid? SessaoTreinamentoId,
        OrigemCertificadoTreinamento Origem, string? ArquivoContentType, Guid? ArquivoCriadoPor, DateTime? ArquivoCriadoEm);

    private static IQueryable<Linha> Projetar(IQueryable<Treinamento> q) => q.Select(t => new Linha(
        t.Id, t.TrabalhadorId, t.Trabalhador!.Nome, t.Trabalhador.ObraId, t.Trabalhador.Obra!.Nome,
        t.CursoTreinamentoId, t.CursoTreinamento!.Nome, t.CursoTreinamento.AtendeNr6, t.DataRealizacao, t.SessaoTreinamentoId,
        t.OrigemCertificado,
        t.ArquivoCertificado != null ? t.ArquivoCertificado.ContentType : null,
        t.ArquivoCertificado != null ? t.ArquivoCertificado.CreatedBy : null,
        t.ArquivoCertificado != null ? (DateTime?)t.ArquivoCertificado.CreatedAtUtc : null));
}

// Contagem para o aviso no topo de Treinamentos.
public record ResumoCertificadosSemNumeroDto(int SemNumero, int ParaLerComIa);

public record ObterResumoCertificadosSemNumeroQuery : IRequest<ResumoCertificadosSemNumeroDto>;

public class ObterResumoCertificadosSemNumeroQueryHandler : IRequestHandler<ObterResumoCertificadosSemNumeroQuery, ResumoCertificadosSemNumeroDto>
{
    private readonly IAppDbContext _db;
    public ObterResumoCertificadosSemNumeroQueryHandler(IAppDbContext db) => _db = db;

    public async Task<ResumoCertificadosSemNumeroDto> Handle(ObterResumoCertificadosSemNumeroQuery request, CancellationToken ct)
    {
        var deixados = _db.LeiturasNumeroCertificado
            .Where(l => l.Situacao == SituacaoLeituraNumeroCertificado.DeixadoSemNumero).Select(l => l.TreinamentoId);
        var lidos = _db.LeiturasNumeroCertificado
            .Where(l => l.Situacao != SituacaoLeituraNumeroCertificado.Falhou).Select(l => l.TreinamentoId);
        var semNumero = _db.Treinamentos.NoEscopoDoTrabalhador(_db, t => t.TrabalhadorId)
            .Where(t => t.Trabalhador!.Ativo)
            .Where(t => t.NumeroCertificado == null || t.NumeroCertificado.Trim() == "")
            .Where(t => !deixados.Contains(t.Id));
        var total = await semNumero.CountAsync(ct);
        var paraLer = await semNumero.CountAsync(t => t.ArquivoCertificado != null && !lidos.Contains(t.Id), ct);
        return new ResumoCertificadosSemNumeroDto(total, paraLer);
    }
}

// ---------- Ações ----------

// "Ler com IA": lê um certificado agora (a tela chama um por vez e mostra o progresso).
public record LerNumeroCertificadoComIaCommand(Guid TreinamentoId) : IRequest<LeituraNumeroCertificadoDto?>;

public class LerNumeroCertificadoComIaCommandHandler : IRequestHandler<LerNumeroCertificadoComIaCommand, LeituraNumeroCertificadoDto?>
{
    private readonly IAppDbContext _db;
    private readonly LeitorNumeroCertificado _leitor;

    public LerNumeroCertificadoComIaCommandHandler(IAppDbContext db, LeitorNumeroCertificado leitor)
    {
        _db = db;
        _leitor = leitor;
    }

    public async Task<LeituraNumeroCertificadoDto?> Handle(LerNumeroCertificadoComIaCommand request, CancellationToken ct)
    {
        var existe = await _db.Treinamentos.NoEscopoDoTrabalhador(_db, t => t.TrabalhadorId).AnyAsync(t => t.Id == request.TreinamentoId, ct);
        if (!existe) throw new KeyNotFoundException("Treinamento não encontrado.");
        var l = await _leitor.LerAsync(request.TreinamentoId, ct);
        return l is null ? null : new LeituraNumeroCertificadoDto(
            ListarCertificadosSemNumeroQueryHandler.Rotulo(l.Situacao),
            LeitorNumeroCertificado.Confiavel(l.Situacao, l.NomeConfere, l.CursoConfere, l.DataConfere),
            l.NumeroLido, l.NomeLido, l.CursoLido, l.DataLida, l.NomeConfere, l.CursoConfere, l.DataConfere, l.Mensagem, l.LidoEmUtc,
            null, null, null);
    }
}

public record NumeroCertificadoConfirmado(Guid TreinamentoId, string Numero);

// Confirmar (um ou em lote): grava o número no treinamento e registra quem confirmou. Treinamento que já ganhou
// número no meio-tempo é ignorado (não sobrescreve). Devolve quantos foram gravados.
public record ConfirmarNumerosCertificadoCommand(List<NumeroCertificadoConfirmado> Itens) : IRequest<int>;

public class ConfirmarNumerosCertificadoCommandHandler : IRequestHandler<ConfirmarNumerosCertificadoCommand, int>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _usuario;

    public ConfirmarNumerosCertificadoCommandHandler(IAppDbContext db, ICurrentUserService usuario)
    {
        _db = db;
        _usuario = usuario;
    }

    public async Task<int> Handle(ConfirmarNumerosCertificadoCommand request, CancellationToken ct)
    {
        var itens = request.Itens
            .Select(i => i with { Numero = (i.Numero ?? string.Empty).Trim() })
            .GroupBy(i => i.TreinamentoId).Select(g => g.Last()).ToList();
        if (itens.Count == 0) return 0;
        if (itens.Any(i => i.Numero.Length == 0))
            throw new InvalidOperationException("Informe o número do certificado.");
        if (itens.Any(i => i.Numero.Length > 100))
            throw new InvalidOperationException("O número do certificado deve ter no máximo 100 caracteres.");

        var ids = itens.Select(i => i.TreinamentoId).ToList();
        var treinamentos = await _db.Treinamentos.NoEscopoDoTrabalhador(_db, t => t.TrabalhadorId)
            .Where(t => ids.Contains(t.Id)).ToListAsync(ct);
        var leituras = await _db.LeiturasNumeroCertificado.Where(l => ids.Contains(l.TreinamentoId)).ToListAsync(ct);

        var agora = DateTime.UtcNow;
        var gravados = 0;
        foreach (var item in itens)
        {
            var t = treinamentos.FirstOrDefault(x => x.Id == item.TreinamentoId);
            if (t is null || !string.IsNullOrWhiteSpace(t.NumeroCertificado)) continue;
            t.NumeroCertificado = item.Numero;

            var l = leituras.FirstOrDefault(x => x.TreinamentoId == t.Id);
            if (l is null)
            {
                l = new LeituraNumeroCertificado { TreinamentoId = t.Id, LidoEmUtc = agora };
                _db.LeiturasNumeroCertificado.Add(l);
            }
            l.Situacao = SituacaoLeituraNumeroCertificado.Confirmado;
            l.NumeroConfirmado = item.Numero;
            l.ConfirmadoPorUsuarioId = _usuario.UsuarioId;
            l.ConfirmadoEmUtc = agora;
            gravados++;
        }
        await _db.SaveChangesAsync(ct);
        return gravados;
    }
}

// "Deixar sem número": o certificado sai da lista de pendentes (fica em Concluídos, com quem decidiu).
public record DeixarCertificadoSemNumeroCommand(Guid TreinamentoId) : IRequest;

public class DeixarCertificadoSemNumeroCommandHandler : IRequestHandler<DeixarCertificadoSemNumeroCommand>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _usuario;

    public DeixarCertificadoSemNumeroCommandHandler(IAppDbContext db, ICurrentUserService usuario)
    {
        _db = db;
        _usuario = usuario;
    }

    public async Task Handle(DeixarCertificadoSemNumeroCommand request, CancellationToken ct)
    {
        var existe = await _db.Treinamentos.NoEscopoDoTrabalhador(_db, t => t.TrabalhadorId).AnyAsync(t => t.Id == request.TreinamentoId, ct);
        if (!existe) throw new KeyNotFoundException("Treinamento não encontrado.");
        var l = await _db.LeiturasNumeroCertificado.FirstOrDefaultAsync(x => x.TreinamentoId == request.TreinamentoId, ct);
        var agora = DateTime.UtcNow;
        if (l is null)
        {
            l = new LeituraNumeroCertificado { TreinamentoId = request.TreinamentoId, LidoEmUtc = agora };
            _db.LeiturasNumeroCertificado.Add(l);
        }
        l.Situacao = SituacaoLeituraNumeroCertificado.DeixadoSemNumero;
        l.ConfirmadoPorUsuarioId = _usuario.UsuarioId;
        l.ConfirmadoEmUtc = agora;
        await _db.SaveChangesAsync(ct);
    }
}

// Liga/desliga a releitura automática de certificado novo anexado sem número.
public record DefinirReleituraAutomaticaCertificadoCommand(bool Ligada) : IRequest;

public class DefinirReleituraAutomaticaCertificadoCommandHandler : IRequestHandler<DefinirReleituraAutomaticaCertificadoCommand>
{
    private readonly IAppDbContext _db;
    public DefinirReleituraAutomaticaCertificadoCommandHandler(IAppDbContext db) => _db = db;

    public async Task Handle(DefinirReleituraAutomaticaCertificadoCommand request, CancellationToken ct)
    {
        var config = await _db.ConfiguracoesReleituraCertificado.FirstOrDefaultAsync(ct);
        if (config is null)
        {
            config = new ConfiguracaoReleituraCertificado();
            _db.ConfiguracoesReleituraCertificado.Add(config);
        }
        config.ReleituraAutomatica = request.Ligada;
        await _db.SaveChangesAsync(ct);
    }
}
