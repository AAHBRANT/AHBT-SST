using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.ExigenciasCliente;

public static class RegrasDireitoRecusa
{
    public const RiscoDireitoRecusa TodosRiscos = RiscoDireitoRecusa.OrganizacaoLimpeza | RiscoDireitoRecusa.BloqueioEnergiaZero
        | RiscoDireitoRecusa.QuedaAltura | RiscoDireitoRecusa.PartesMoveis | RiscoDireitoRecusa.Outro;

    // Em qualquer situação antes de Encerrado a atividade continua parada (PR-029, item 4).
    public static SituacaoDireitoRecusa Situacao(bool? procede, bool? acaoAdequada, DateTime? encerramento) =>
        encerramento is not null ? SituacaoDireitoRecusa.Encerrado
        : procede is null ? SituacaoDireitoRecusa.AguardandoGestao
        : acaoAdequada is null ? SituacaoDireitoRecusa.AguardandoSst
        : acaoAdequada == false ? SituacaoDireitoRecusa.GestaoRever
        : SituacaoDireitoRecusa.AguardandoEncerramento;

    public static SituacaoDireitoRecusa Situacao(DireitoRecusa r) => Situacao(r.RiscoProcede, r.AcaoAdequada, r.DataEncerramento);
}

// Sem o nome de quem recusou: a lista é aberta a toda a equipe (LGPD, PR-029 item 4).
public record DireitoRecusaResumoDto(Guid Id, string Numero, DateTime Data, string Empresa, string Local, SituacaoDireitoRecusa Situacao, bool? RiscoProcede);

public class DireitoRecusaDto
{
    public Guid Id { get; set; }
    public Guid ObraId { get; set; }
    public string ObraNome { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public SituacaoDireitoRecusa Situacao { get; set; }
    public DateTime Data { get; set; }
    public string Empresa { get; set; } = string.Empty;
    public string GestorImediato { get; set; } = string.Empty;
    public string NomeIdentificou { get; set; } = string.Empty;
    public int PessoasEnvolvidas { get; set; }
    public string Local { get; set; } = string.Empty;
    public OrigemDireitoRecusa OrigemAtividade { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public RiscoDireitoRecusa Riscos { get; set; }
    public string? OutroRisco { get; set; }
    public bool? RiscoProcede { get; set; }
    public bool? PossivelControlar { get; set; }
    public string? RecomendacoesGestao { get; set; }
    public string? AvaliadorGestao { get; set; }
    public DateTime? DataAvaliacaoGestao { get; set; }
    public bool? AcaoAdequada { get; set; }
    public string? ComentariosSst { get; set; }
    public string? AvaliadorSst { get; set; }
    public DateTime? DataAvaliacaoSst { get; set; }
    public bool? RiscoEliminado { get; set; }
    public bool? AindaExisteRisco { get; set; }
    public string? ResponsavelEncerramento { get; set; }
    public DateTime? DataEncerramento { get; set; }
    public DateTime? DataDivulgacao { get; set; }
    public string? FormaDivulgacao { get; set; }
    public string? AssinadoNome { get; set; }
    // Muda a cada gravação: quem salva por cima de uma versão antiga recebe aviso.
    public string Versao { get; set; } = string.Empty;
}

public interface IDireitoRecusaPdfService
{
    byte[] Formulario(DireitoRecusaDto recusa, bool preservarNomes);
    byte[] Placa(DireitoRecusaDto recusa);
}

internal static class DireitoRecusaAcesso
{
    public static async Task<DireitoRecusa> CarregarAsync(IAppDbContext db, Guid id, CancellationToken ct)
    {
        var r = await db.DireitosRecusa.Include(x => x.Obra).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException("Direito de Recusa não encontrado.");
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, r.ObraId, ct);
        return r;
    }

    // Para gravar uma etapa: confere a versão e recusa mudança depois de encerrado.
    public static async Task<DireitoRecusa> AbertoAsync(IAppDbContext db, Guid id, string versao, CancellationToken ct)
    {
        var r = await CarregarAsync(db, id, ct);
        if (Versao(r) != versao) throw new InvalidOperationException("Outra pessoa alterou este registro enquanto você preenchia. Recarregue a tela.");
        if (r.DataEncerramento is not null) throw new InvalidOperationException("Este Direito de Recusa já foi encerrado e não pode ser alterado.");
        return r;
    }

    public static string Versao(DireitoRecusa r) => (r.UpdatedAtUtc ?? r.CreatedAtUtc).Ticks.ToString();

    public static void DataValida<T>(IRuleBuilder<T, DateTime> regra) => regra.NotEmpty().WithMessage("Informe a data.")
        .Must(d => d.Date <= FusoBrasilia.Hoje()).WithMessage("A data não pode ser futura.");
}

// ---------- Consulta ----------
public record ListarDireitosRecusaQuery(Guid ObraId) : IRequest<List<DireitoRecusaResumoDto>>;

public class ListarDireitosRecusaQueryHandler(IAppDbContext db) : IRequestHandler<ListarDireitosRecusaQuery, List<DireitoRecusaResumoDto>>
{
    public async Task<List<DireitoRecusaResumoDto>> Handle(ListarDireitosRecusaQuery q, CancellationToken ct)
    {
        await ExigenciasClienteAcesso.ObraAtivaAsync(db, q.ObraId, ct);
        var lista = await db.DireitosRecusa.AsNoTracking().Where(r => r.ObraId == q.ObraId).OrderByDescending(r => r.Data).ThenByDescending(r => r.CreatedAtUtc)
            .Select(r => new { r.Id, r.Numero, r.Data, r.Empresa, r.Local, r.RiscoProcede, r.AcaoAdequada, r.DataEncerramento }).ToListAsync(ct);
        return lista.Select(r => new DireitoRecusaResumoDto(r.Id, r.Numero, r.Data, r.Empresa, r.Local,
            RegrasDireitoRecusa.Situacao(r.RiscoProcede, r.AcaoAdequada, r.DataEncerramento), r.RiscoProcede)).ToList();
    }
}

public record ObterDireitoRecusaQuery(Guid Id) : IRequest<DireitoRecusaDto>;

public class ObterDireitoRecusaQueryHandler(IAppDbContext db) : IRequestHandler<ObterDireitoRecusaQuery, DireitoRecusaDto>
{
    public async Task<DireitoRecusaDto> Handle(ObterDireitoRecusaQuery q, CancellationToken ct)
    {
        var r = await DireitoRecusaAcesso.CarregarAsync(db, q.Id, ct);
        return new()
        {
            Id = r.Id, ObraId = r.ObraId, ObraNome = r.Obra!.Nome, Numero = r.Numero, Situacao = RegrasDireitoRecusa.Situacao(r), Data = r.Data,
            Empresa = r.Empresa, GestorImediato = r.GestorImediato, NomeIdentificou = r.NomeIdentificou, PessoasEnvolvidas = r.PessoasEnvolvidas,
            Local = r.Local, OrigemAtividade = r.OrigemAtividade, Descricao = r.Descricao, Riscos = r.Riscos, OutroRisco = r.OutroRisco,
            RiscoProcede = r.RiscoProcede, PossivelControlar = r.PossivelControlar, RecomendacoesGestao = r.RecomendacoesGestao,
            AvaliadorGestao = r.AvaliadorGestao, DataAvaliacaoGestao = r.DataAvaliacaoGestao, AcaoAdequada = r.AcaoAdequada,
            ComentariosSst = r.ComentariosSst, AvaliadorSst = r.AvaliadorSst, DataAvaliacaoSst = r.DataAvaliacaoSst,
            RiscoEliminado = r.RiscoEliminado, AindaExisteRisco = r.AindaExisteRisco, ResponsavelEncerramento = r.ResponsavelEncerramento,
            DataEncerramento = r.DataEncerramento, DataDivulgacao = r.DataDivulgacao, FormaDivulgacao = r.FormaDivulgacao,
            AssinadoNome = r.AssinadoNome, Versao = DireitoRecusaAcesso.Versao(r),
        };
    }
}

// ---------- Etapa 1: registro ----------
public record RegistroDireitoRecusa(DateTime Data, string Empresa, string GestorImediato, string NomeIdentificou, int PessoasEnvolvidas,
    string Local, OrigemDireitoRecusa OrigemAtividade, string Descricao, RiscoDireitoRecusa Riscos, string? OutroRisco);

// Id nulo = novo. Corrigir só antes da avaliação da gestão: depois, a avaliação ficaria sobre um texto diferente.
public record SalvarDireitoRecusaCommand(Guid? Id, Guid ObraId, RegistroDireitoRecusa Registro, string? Versao) : IRequest<Guid>;

public class SalvarDireitoRecusaCommandValidator : AbstractValidator<SalvarDireitoRecusaCommand>
{
    public SalvarDireitoRecusaCommandValidator()
    {
        RuleFor(x => x.Registro).NotNull();
        When(x => x.Registro is not null, () =>
        {
            DireitoRecusaAcesso.DataValida(RuleFor(x => x.Registro.Data));
            RuleFor(x => x.Registro.Empresa).NotEmpty().WithMessage("Informe a empresa.").MaximumLength(200);
            RuleFor(x => x.Registro.GestorImediato).NotEmpty().WithMessage("Informe o gestor imediato ou responsável InterCement.").MaximumLength(200);
            RuleFor(x => x.Registro.NomeIdentificou).NotEmpty().WithMessage("Informe quem identificou o risco.").MaximumLength(200);
            RuleFor(x => x.Registro.PessoasEnvolvidas).InclusiveBetween(1, 9999).WithMessage("Informe quantas pessoas estão na atividade.");
            RuleFor(x => x.Registro.Local).NotEmpty().WithMessage("Informe o local ou equipamento.").MaximumLength(200);
            RuleFor(x => x.Registro.OrigemAtividade).IsInEnum().WithMessage("Marque GP, Rotina ou Engenharia.");
            RuleFor(x => x.Registro.Descricao).NotEmpty().WithMessage("Descreva a condição observada.").MaximumLength(1500);
            RuleFor(x => x.Registro.Riscos).Must(r => r != 0 && (r & ~RegrasDireitoRecusa.TodosRiscos) == 0).WithMessage("Marque a que o risco está relacionado.");
            RuleFor(x => x.Registro.OutroRisco).MaximumLength(120);
            RuleFor(x => x.Registro.OutroRisco).NotEmpty().When(x => x.Registro.Riscos.HasFlag(RiscoDireitoRecusa.Outro)).WithMessage("Escreva qual é o outro risco.");
        });
    }
}

public class SalvarDireitoRecusaCommandHandler(IAppDbContext db, IGeradorNumeroDocumentoService numerador) : IRequestHandler<SalvarDireitoRecusaCommand, Guid>
{
    public async Task<Guid> Handle(SalvarDireitoRecusaCommand c, CancellationToken ct)
    {
        DireitoRecusa r;
        if (c.Id is { } id)
        {
            r = await DireitoRecusaAcesso.AbertoAsync(db, id, c.Versao ?? "", ct);
            if (r.RiscoProcede is not null) throw new InvalidOperationException("A gestão já avaliou. O registro não pode mais ser alterado.");
        }
        else
        {
            await ExigenciasClienteAcesso.ObraAtivaAsync(db, c.ObraId, ct);
            db.DireitosRecusa.Add(r = new DireitoRecusa { ObraId = c.ObraId, Numero = await numerador.GerarAsync("DR", ct) });
        }
        var d = c.Registro;
        r.Data = d.Data.Date;
        r.Empresa = d.Empresa.Trim();
        r.GestorImediato = d.GestorImediato.Trim();
        r.NomeIdentificou = d.NomeIdentificou.Trim();
        r.PessoasEnvolvidas = d.PessoasEnvolvidas;
        r.Local = d.Local.Trim();
        r.OrigemAtividade = d.OrigemAtividade;
        r.Descricao = d.Descricao.Trim();
        r.Riscos = d.Riscos;
        r.OutroRisco = d.Riscos.HasFlag(RiscoDireitoRecusa.Outro) ? ExigenciasClienteAcesso.Texto(d.OutroRisco) : null;
        await db.SaveChangesAsync(ct);
        return r.Id;
    }
}

// ---------- Etapa 2: avaliação pela gestão ----------
public record AvaliarGestaoDireitoRecusaCommand(Guid Id, bool? RiscoProcede, bool? PossivelControlar, string? Recomendacoes, string? Avaliador,
    DateTime Data, string Versao) : IRequest;

public class AvaliarGestaoDireitoRecusaCommandValidator : AbstractValidator<AvaliarGestaoDireitoRecusaCommand>
{
    public AvaliarGestaoDireitoRecusaCommandValidator()
    {
        RuleFor(x => x.RiscoProcede).NotNull().WithMessage("Responda se o risco procede.");
        RuleFor(x => x.PossivelControlar).NotNull().WithMessage("Responda se é possível eliminar ou controlar os riscos.");
        RuleFor(x => x.Recomendacoes).NotEmpty().WithMessage(x => x.RiscoProcede == false
            ? "Registre o esclarecimento dado a quem recusou: quais controles existem e por que são eficazes."
            : "Registre as medidas combinadas com quem recusou.").MaximumLength(1500);
        RuleFor(x => x.Avaliador).NotEmpty().WithMessage("Informe o nome do gerente ou coordenador.").MaximumLength(200);
        DireitoRecusaAcesso.DataValida(RuleFor(x => x.Data));
    }
}

public class AvaliarGestaoDireitoRecusaCommandHandler(IAppDbContext db) : IRequestHandler<AvaliarGestaoDireitoRecusaCommand>
{
    public async Task Handle(AvaliarGestaoDireitoRecusaCommand c, CancellationToken ct)
    {
        var r = await DireitoRecusaAcesso.AbertoAsync(db, c.Id, c.Versao, ct);
        if (c.Data.Date < r.Data) throw new InvalidOperationException("A avaliação não pode ser anterior ao registro.");
        r.RiscoProcede = c.RiscoProcede;
        r.PossivelControlar = c.PossivelControlar;
        r.RecomendacoesGestao = c.Recomendacoes!.Trim();
        r.AvaliadorGestao = c.Avaliador!.Trim();
        r.DataAvaliacaoGestao = c.Data.Date;
        // Mudou a ação, a Segurança do Trabalho avalia de novo.
        (r.AcaoAdequada, r.ComentariosSst, r.AvaliadorSst, r.DataAvaliacaoSst) = (null, null, null, null);
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Etapa 3: avaliação pela Segurança do Trabalho ----------
public record AvaliarSstDireitoRecusaCommand(Guid Id, bool? AcaoAdequada, string? Comentarios, string? Avaliador, DateTime Data, string Versao) : IRequest;

public class AvaliarSstDireitoRecusaCommandValidator : AbstractValidator<AvaliarSstDireitoRecusaCommand>
{
    public AvaliarSstDireitoRecusaCommandValidator()
    {
        RuleFor(x => x.AcaoAdequada).NotNull().WithMessage("Responda se a ação definida é adequada.");
        RuleFor(x => x.Comentarios).MaximumLength(1500);
        RuleFor(x => x.Comentarios).NotEmpty().When(x => x.AcaoAdequada == false).WithMessage("Explique o que a gestão precisa rever.");
        RuleFor(x => x.Avaliador).NotEmpty().WithMessage("Informe o nome de quem avaliou pela Segurança do Trabalho.").MaximumLength(200);
        DireitoRecusaAcesso.DataValida(RuleFor(x => x.Data));
    }
}

public class AvaliarSstDireitoRecusaCommandHandler(IAppDbContext db) : IRequestHandler<AvaliarSstDireitoRecusaCommand>
{
    public async Task Handle(AvaliarSstDireitoRecusaCommand c, CancellationToken ct)
    {
        var r = await DireitoRecusaAcesso.AbertoAsync(db, c.Id, c.Versao, ct);
        if (r.RiscoProcede is null) throw new InvalidOperationException("A gestão precisa avaliar primeiro.");
        if (c.Data.Date < r.DataAvaliacaoGestao) throw new InvalidOperationException("A data não pode ser anterior à avaliação da gestão.");
        r.AcaoAdequada = c.AcaoAdequada;
        r.ComentariosSst = ExigenciasClienteAcesso.Texto(c.Comentarios);
        r.AvaliadorSst = c.Avaliador!.Trim();
        r.DataAvaliacaoSst = c.Data.Date;
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Etapa 4: encerramento (libera a retomada) ----------
public record EncerrarDireitoRecusaCommand(Guid Id, bool? RiscoEliminado, bool? AindaExisteRisco, string? Responsavel, DateTime Data, string Versao) : IRequest;

public class EncerrarDireitoRecusaCommandValidator : AbstractValidator<EncerrarDireitoRecusaCommand>
{
    public EncerrarDireitoRecusaCommandValidator()
    {
        RuleFor(x => x.RiscoEliminado).Equal(true).WithMessage("Só encerre com o risco eliminado ou controlado. Até lá a atividade continua parada.");
        RuleFor(x => x.AindaExisteRisco).Equal(false).WithMessage("Ainda há risco para as pessoas da área: a atividade continua parada.");
        RuleFor(x => x.Responsavel).NotEmpty().WithMessage("Informe o responsável pelo encerramento.").MaximumLength(200);
        DireitoRecusaAcesso.DataValida(RuleFor(x => x.Data));
    }
}

public class EncerrarDireitoRecusaCommandHandler(IAppDbContext db) : IRequestHandler<EncerrarDireitoRecusaCommand>
{
    public async Task Handle(EncerrarDireitoRecusaCommand c, CancellationToken ct)
    {
        var r = await DireitoRecusaAcesso.AbertoAsync(db, c.Id, c.Versao, ct);
        if (r.AcaoAdequada != true) throw new InvalidOperationException("A Segurança do Trabalho precisa considerar a ação adequada antes do encerramento.");
        if (c.Data.Date < r.DataAvaliacaoSst) throw new InvalidOperationException("A data não pode ser anterior à avaliação da Segurança do Trabalho.");
        r.RiscoEliminado = c.RiscoEliminado;
        r.AindaExisteRisco = c.AindaExisteRisco;
        r.ResponsavelEncerramento = c.Responsavel!.Trim();
        r.DataEncerramento = c.Data.Date;
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Divulgação e formulário assinado (valem também depois de encerrado) ----------
public record DivulgarDireitoRecusaCommand(Guid Id, DateTime Data, string? Forma) : IRequest;

public class DivulgarDireitoRecusaCommandValidator : AbstractValidator<DivulgarDireitoRecusaCommand>
{
    public DivulgarDireitoRecusaCommandValidator()
    {
        DireitoRecusaAcesso.DataValida(RuleFor(x => x.Data));
        RuleFor(x => x.Forma).NotEmpty().WithMessage("Informe onde foi divulgado.").MaximumLength(200);
    }
}

public class DivulgarDireitoRecusaCommandHandler(IAppDbContext db) : IRequestHandler<DivulgarDireitoRecusaCommand>
{
    public async Task Handle(DivulgarDireitoRecusaCommand c, CancellationToken ct)
    {
        var r = await DireitoRecusaAcesso.CarregarAsync(db, c.Id, ct);
        if (c.Data.Date < r.Data) throw new InvalidOperationException("A divulgação não pode ser anterior ao registro.");
        r.DataDivulgacao = c.Data.Date;
        r.FormaDivulgacao = c.Forma!.Trim();
        await db.SaveChangesAsync(ct);
    }
}

public record AnexarAssinadoDireitoRecusaCommand(Guid Id, ArquivoExigencia? Arquivo) : IRequest;

public class AnexarAssinadoDireitoRecusaCommandValidator : AbstractValidator<AnexarAssinadoDireitoRecusaCommand>
{
    public AnexarAssinadoDireitoRecusaCommandValidator() => RuleFor(x => x.Arquivo).NotNull().WithMessage("Escolha o arquivo.")
        .Must(ExigenciasClienteAcesso.ArquivoValido).WithMessage(ExigenciasClienteAcesso.MensagemArquivo);
}

public class AnexarAssinadoDireitoRecusaCommandHandler(IAppDbContext db) : IRequestHandler<AnexarAssinadoDireitoRecusaCommand>
{
    public async Task Handle(AnexarAssinadoDireitoRecusaCommand c, CancellationToken ct)
    {
        var r = await DireitoRecusaAcesso.CarregarAsync(db, c.Id, ct);
        // Assinado antes do encerramento ficaria incompleto: falta a última assinatura.
        if (r.DataEncerramento is null) throw new InvalidOperationException("Encerre antes de anexar o formulário com todas as assinaturas.");
        (r.AssinadoNome, r.AssinadoContentType, r.AssinadoConteudo) = (Path.GetFileName(c.Arquivo!.Nome), c.Arquivo.ContentType, c.Arquivo.Conteudo);
        await db.SaveChangesAsync(ct);
    }
}

public record BaixarAssinadoDireitoRecusaQuery(Guid Id) : IRequest<ArquivoExigencia>;

public class BaixarAssinadoDireitoRecusaQueryHandler(IAppDbContext db) : IRequestHandler<BaixarAssinadoDireitoRecusaQuery, ArquivoExigencia>
{
    public async Task<ArquivoExigencia> Handle(BaixarAssinadoDireitoRecusaQuery q, CancellationToken ct)
    {
        var r = await DireitoRecusaAcesso.CarregarAsync(db, q.Id, ct);
        return r.AssinadoConteudo is null ? throw new KeyNotFoundException("Formulário assinado não anexado.")
            : new(r.AssinadoNome!, r.AssinadoContentType!, r.AssinadoConteudo);
    }
}

public record ExcluirDireitoRecusaCommand(Guid Id) : IRequest;

public class ExcluirDireitoRecusaCommandHandler(IAppDbContext db) : IRequestHandler<ExcluirDireitoRecusaCommand>
{
    public async Task Handle(ExcluirDireitoRecusaCommand c, CancellationToken ct)
    {
        (await DireitoRecusaAcesso.CarregarAsync(db, c.Id, ct)).Ativo = false;
        await db.SaveChangesAsync(ct);
    }
}

// ---------- PDF ----------
public enum PdfDireitoRecusa { Formulario = 1, Divulgacao = 2, Placa = 3 }

public record ExportarDireitoRecusaPdfQuery(Guid Id, PdfDireitoRecusa Tipo) : IRequest<ArquivoExigencia>;

public class ExportarDireitoRecusaPdfQueryHandler(IMediator mediator, IDireitoRecusaPdfService pdf) : IRequestHandler<ExportarDireitoRecusaPdfQuery, ArquivoExigencia>
{
    public async Task<ArquivoExigencia> Handle(ExportarDireitoRecusaPdfQuery q, CancellationToken ct)
    {
        var r = await mediator.Send(new ObterDireitoRecusaQuery(q.Id), ct);
        if (q.Tipo == PdfDireitoRecusa.Placa && r.Situacao == SituacaoDireitoRecusa.Encerrado)
            throw new InvalidOperationException("Este Direito de Recusa já foi encerrado: a placa deve ser retirada.");
        return q.Tipo switch
        {
            PdfDireitoRecusa.Placa => new($"{r.Numero}-placa.pdf", "application/pdf", pdf.Placa(r)),
            PdfDireitoRecusa.Divulgacao => new($"{r.Numero}-divulgacao.pdf", "application/pdf", pdf.Formulario(r, true)),
            _ => new($"{r.Numero}.pdf", "application/pdf", pdf.Formulario(r, false)),
        };
    }
}
