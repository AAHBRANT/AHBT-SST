using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Temas;

public record LinhaItemPlanilha(int Linha, string Identificacao, string? Descricao, DadosItemInspecionavel Dados, List<string> Erros);

public interface IPlanilhaItensInspecao
{
    byte[] Modelo(string tema, bool extintor);

    // Lança InvalidOperationException com mensagem para o usuário quando o arquivo não é a planilha esperada.
    List<LinhaItemPlanilha> Ler(byte[] conteudo);
}

public record ModeloPlanilhaItensQuery(Guid TemaInspecaoId) : IRequest<byte[]>;

public class ModeloPlanilhaItensQueryHandler : IRequestHandler<ModeloPlanilhaItensQuery, byte[]>
{
    private readonly IAppDbContext _db;
    private readonly IPlanilhaItensInspecao _planilha;

    public ModeloPlanilhaItensQueryHandler(IAppDbContext db, IPlanilhaItensInspecao planilha)
    {
        _db = db;
        _planilha = planilha;
    }

    public async Task<byte[]> Handle(ModeloPlanilhaItensQuery request, CancellationToken ct)
    {
        var nome = await _db.TemasInspecao.Where(t => t.Id == request.TemaInspecaoId).Select(t => t.Nome).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException($"Tema {request.TemaInspecaoId} não encontrado.");
        return _planilha.Modelo(nome, TemaExtintor.Eh(nome));
    }
}

// Cadastro em lote: ou entra tudo, ou nada, com a lista do que corrigir. Item já cadastrado na obra é pulado, para a
// pessoa poder completar a mesma planilha e enviar de novo.
public record ImportarItensInspecionaveisCommand(
    Guid TemaInspecaoId, Guid ObraId, byte[] Conteudo, int? PeriodicidadeInspecaoDias, Guid? ResponsavelInspecaoUsuarioId) : IRequest<ResultadoImportacaoItens>;

public record ResultadoImportacaoItens(int Cadastrados, int JaExistiam);

public class ImportarItensInspecionaveisCommandValidator : AbstractValidator<ImportarItensInspecionaveisCommand>
{
    public ImportarItensInspecionaveisCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty().WithMessage("Selecione a obra dos itens.");
        RuleFor(x => x.Conteudo).NotEmpty().WithMessage("Envie a planilha.")
            .Must(c => c.Length <= 5 * 1024 * 1024).WithMessage("A planilha deve ter no máximo 5 MB.");
        RuleFor(x => x.PeriodicidadeInspecaoDias)
            .InclusiveBetween(PeriodicidadeInspecao.MinimoDias, PeriodicidadeInspecao.MaximoDias)
            .When(x => x.PeriodicidadeInspecaoDias.HasValue)
            .WithMessage($"A periodicidade deve ficar entre {PeriodicidadeInspecao.MinimoDias} e {PeriodicidadeInspecao.MaximoDias} dias.");
        RuleFor(x => x.ResponsavelInspecaoUsuarioId).NotEmpty()
            .When(x => x.PeriodicidadeInspecaoDias.HasValue)
            .WithMessage("Designe quem será avisado da inspeção periódica.");
    }
}

public class ImportarItensInspecionaveisCommandHandler : IRequestHandler<ImportarItensInspecionaveisCommand, ResultadoImportacaoItens>
{
    private const int MaximoLinhas = 1000;
    private readonly IAppDbContext _db;
    private readonly IPlanilhaItensInspecao _planilha;

    public ImportarItensInspecionaveisCommandHandler(IAppDbContext db, IPlanilhaItensInspecao planilha)
    {
        _db = db;
        _planilha = planilha;
    }

    public async Task<ResultadoImportacaoItens> Handle(ImportarItensInspecionaveisCommand request, CancellationToken ct)
    {
        var tema = await _db.TemasInspecao.FirstOrDefaultAsync(t => t.Id == request.TemaInspecaoId, ct)
            ?? throw new KeyNotFoundException($"Tema {request.TemaInspecaoId} não encontrado.");
        if (!await _db.Obras.AnyAsync(o => o.Id == request.ObraId, ct))
            throw new KeyNotFoundException($"Obra {request.ObraId} não encontrada.");
        if (tema.SomenteInterCement && !await ModeloInspecaoDaObra.SegueInterCementAsync(_db, request.ObraId, ct))
            throw new InvalidOperationException($"\"{tema.Nome}\" é um modelo da InterCement e só vale para obra que segue as exigências dela.");
        if (request.ResponsavelInspecaoUsuarioId is { } resp && !await _db.Usuarios.AnyAsync(u => u.Id == resp, ct))
            throw new KeyNotFoundException($"Usuário {resp} não encontrado.");

        var linhas = _planilha.Ler(request.Conteudo);
        if (linhas.Count == 0) throw new InvalidOperationException("A planilha não tem nenhum item preenchido.");
        if (linhas.Count > MaximoLinhas) throw new InvalidOperationException($"A planilha tem mais de {MaximoLinhas} itens. Divida em partes.");

        var validador = new DadosItemInspecionavelValidator();
        var erros = new List<string>();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in linhas)
        {
            var daLinha = new List<string>(l.Erros);
            if (l.Identificacao.Length == 0) daLinha.Add("falta a identificação");
            else if (l.Identificacao.Length > 150) daLinha.Add("a identificação passa de 150 caracteres");
            else if (!vistos.Add(l.Identificacao)) daLinha.Add($"\"{l.Identificacao}\" está repetido na planilha");
            if (l.Descricao?.Length > 500) daLinha.Add("a descrição passa de 500 caracteres");
            daLinha.AddRange(validador.Validate(l.Dados).Errors.Select(e => e.ErrorMessage.TrimEnd('.')));
            if (daLinha.Count > 0) erros.Add($"Linha {l.Linha}: {string.Join("; ", daLinha)}.");
        }
        if (erros.Count > 0)
            throw new InvalidOperationException("Nada foi cadastrado. Corrija e envie de novo. " + string.Join(" ", erros.Take(10))
                + (erros.Count > 10 ? $" E mais {erros.Count - 10} linha(s) com problema." : ""));

        var existentes = (await _db.ItensInspecionaveis.Where(i => i.TemaInspecaoId == tema.Id && i.ObraId == request.ObraId)
            .Select(i => i.Identificacao).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var setores = await _db.ItensInspecionaveis.Where(i => i.ObraId == request.ObraId && i.Setor != null)
            .Select(i => i.Setor!).Distinct().ToListAsync(ct);

        var novas = linhas.Where(l => !existentes.Contains(l.Identificacao)).ToList();
        foreach (var l in novas)
        {
            var item = new ItemInspecionavel
            {
                TemaInspecaoId = tema.Id,
                ObraId = request.ObraId,
                Identificacao = l.Identificacao,
                Descricao = l.Descricao,
                PeriodicidadeInspecaoDias = request.PeriodicidadeInspecaoDias,
                ResponsavelInspecaoUsuarioId = request.PeriodicidadeInspecaoDias.HasValue ? request.ResponsavelInspecaoUsuarioId : null,
            };
            l.Dados.Aplicar(item, tema.Nome, setores);
            if (item.Setor is not null && !setores.Contains(item.Setor)) setores.Add(item.Setor);
            _db.ItensInspecionaveis.Add(item);
        }
        await _db.SaveChangesAsync(ct);
        return new ResultadoImportacaoItens(novas.Count, linhas.Count - novas.Count);
    }
}
