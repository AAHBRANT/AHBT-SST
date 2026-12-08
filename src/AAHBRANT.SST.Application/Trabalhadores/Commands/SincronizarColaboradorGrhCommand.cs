using System.Globalization;
using System.Text;
using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Cbo;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.PlanosIntegracao;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Trabalhadores.Commands;

// Upsert de Trabalhador a partir do cadastro do G-RH (Integração G-RH, 2026-09-09 — decisão do
// usuário: G-RH é fonte única de verdade para estes campos, o SST só reflete). Usado tanto pelo
// consumidor de eventos (ServiceBusColaboradorGrhProcessor, um colaborador por vez) quanto pela
// carga inicial (ImportarColaboradoresGrhCommand, em lote) — mesma lógica de correspondência nos
// dois casos, pra não duplicar.
//
// Correspondência: por CPF (via ICpfHashService, nunca decodificando o valor criptografado) —
// inclui trabalhadores soft-deletados (IgnoreQueryFilters), senão uma reativação criaria uma
// segunda linha e colidiria com o índice único de CpfHash. Cargo por Nome (cria Funcao se não
// existir). Obra por Nome — se não encontrada, uma atualização segue sem trocar a obra atual; uma
// criação nova FALHA (ObraId é obrigatório em Trabalhador) até a obra existir no SST com esse nome.
public record SincronizarColaboradorGrhCommand(
    string Cpf,
    string Nome,
    string? Pis,
    string? Ctps,
    DateTime? DataNascimento,
    string? NomeMae,
    string? Endereco,
    string? Municipio,
    string? Uf,
    string? Cep,
    string? Matricula,
    DateTime DataAdmissao,
    DateTime? DataDemissao,
    string CargoNome,
    string? CargoCboCodigo,
    decimal? Salario,
    SituacaoTrabalhador Situacao,
    string? ObraNome,
    DateTime? DataFimExperiencia1,
    DateTime? DataFimExperiencia2,
    string? TamanhoBlusaEpi,
    string? TamanhoCalcaEpi,
    string? TamanhoCalcadoEpi) : IRequest<Guid>
{
    // Fábrica compartilhada pelos dois pontos de entrada do G-RH: a carga inicial em lote
    // (ImportarColaboradoresGrhCommandHandler) e o consumidor do evento contínuo
    // (ServiceBusColaboradorGrhProcessor) — ambos recebem o mesmo ColaboradorGrhDto (contrato de fio
    // único, ver ColaboradorGrhPayload.cs em Infrastructure) e devem aplicar a mesma regra de negócio
    // ao converter pra este comando.
    public static SincronizarColaboradorGrhCommand DoColaboradorGrh(ColaboradorGrhDto c)
    {
        if (string.IsNullOrWhiteSpace(c.CargoNome))
            throw new InvalidOperationException("colaborador sem cargo definido no G-RH.");

        return new SincronizarColaboradorGrhCommand(
            CpfMascarador.ApenasDigitos(c.Cpf),
            c.Nome,
            c.Pis,
            c.Ctps,
            c.DataNascimento,
            c.NomeMae,
            c.Endereco,
            c.Municipio,
            c.Uf,
            c.Cep,
            c.Matricula,
            c.DataAdmissao,
            c.DataDemissao,
            c.CargoNome,
            c.CargoCboCodigo,
            c.Salario,
            c.Situacao,
            c.ObraNome,
            c.DataFimExperiencia1,
            c.DataFimExperiencia2,
            c.TamanhoBlusaEpi,
            c.TamanhoCalcaEpi,
            c.TamanhoCalcadoEpi);
    }
}

public class SincronizarColaboradorGrhCommandValidator : AbstractValidator<SincronizarColaboradorGrhCommand>
{
    public SincronizarColaboradorGrhCommandValidator()
    {
        RuleFor(x => x.Cpf).NotEmpty().Length(11).Matches("^[0-9]+$")
            .Must(CpfValidador.EhValido).WithMessage("CPF inválido.");
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(200);
        // Opcional: o G-RH não rastreia matrícula (vem sempre nula hoje) — diferente da criação manual
        // pela tela do SST, onde continua obrigatória (CriarTrabalhadorCommandValidator).
        RuleFor(x => x.Matricula).MaximumLength(30);
        RuleFor(x => x.DataAdmissao).NotEmpty();
        RuleFor(x => x.CargoNome).NotEmpty().MaximumLength(200);
    }
}

public class SincronizarColaboradorGrhCommandHandler : IRequestHandler<SincronizarColaboradorGrhCommand, Guid>
{
    private readonly IAppDbContext _db;
    private readonly ICpfHashService _cpfHash;
    private readonly IAutenticacaoFacialService? _facial;
    private readonly ILogger<SincronizarColaboradorGrhCommandHandler> _logger;
    private readonly IPlanoIntegracaoService? _planoIntegracao;

    public SincronizarColaboradorGrhCommandHandler(IAppDbContext db, ICpfHashService cpfHash,
        IAutenticacaoFacialService? facial = null, ILogger<SincronizarColaboradorGrhCommandHandler>? logger = null,
        IPlanoIntegracaoService? planoIntegracao = null)
    {
        _db = db;
        _cpfHash = cpfHash;
        _facial = facial;
        _logger = logger ?? NullLogger<SincronizarColaboradorGrhCommandHandler>.Instance;
        _planoIntegracao = planoIntegracao;
    }

    public async Task<Guid> Handle(SincronizarColaboradorGrhCommand request, CancellationToken ct)
    {
        var hash = _cpfHash.CalcularHash(request.Cpf);
        var trabalhador = await _db.Trabalhadores.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.CpfHash == hash, ct);
        // Prestador PJ cadastrado no SST (04/11/2026) com o mesmo CPF de alguém no G-RH: o sync sobrescreveria nome,
        // função, obra e situação (e, com "Desligado", apagaria a biometria que ele usa para assinar). Não mexe.
        if (trabalhador is { Vinculo: TipoVinculo.PrestadorServico })
        {
            _logger.LogInformation("G-RH: CPF de prestador de serviço cadastrado no SST ({TrabalhadorId}); sincronização ignorada.", trabalhador.Id);
            return trabalhador.Id;
        }

        // Incidente real (22/09): o G-RH manda o nome da obra com acentuação normal ("Consórcio
        // Ponte Rio Cuiá"), mas o cadastro correspondente no SST foi digitado sem acento e em
        // caixa alta ("CONSORCIO PONTE RIO CUIA") — comparação por igualdade exata nunca batia,
        // e vários colaboradores (incluindo Hamilton Costa Gomes) ficavam de fora só por isso.
        // Compara ignorando acentuação e maiúsculas/minúsculas (ver NormalizarNomeObra).
        Obra? obra = null;
        if (!string.IsNullOrWhiteSpace(request.ObraNome))
        {
            var nomeNormalizado = NormalizarNomeObra(request.ObraNome);
            var todasObras = await _db.Obras.ToListAsync(ct);
            obra = todasObras.FirstOrDefault(o => NormalizarNomeObra(o.Nome) == nomeNormalizado);
        }

        // Cargo do G-RH vira o nome padrão do PGR ("Motorista De Caminhão Basculante" → "Motorista").
        var nomePadrao = FuncaoPadrao.Nome(request.CargoNome);
        var funcao = await _db.Funcoes.FirstOrDefaultAsync(f => f.Nome == nomePadrao, ct)
            ?? await _db.Funcoes.FirstOrDefaultAsync(f => f.Nome == request.CargoNome, ct);
        // O CBO da função não vem do RH: a fonte é a tabela oficial da CBO, escolhida no PGR (decisão do usuário,
        // 29/10/2026). O CargoCboCodigo vai para o colaborador (08/12/2026): a função é padrão ("Motorista") e o
        // CBO de cada pessoa diz o tipo real.
        if (funcao is null)
        {
            // Trava (08/12/2026, regra do usuário): em obra com PGR só valem as funções do PGR. O sync não cria
            // função nova: quem já existe mantém a função atual; quem é novo não entra até o RH ajustar o cargo.
            var obraTemPgr = obra is not null && await _db.Ghes.AnyAsync(g => g.ObraId == obra.Id, ct);
            if (obraTemPgr)
            {
                if (trabalhador is null)
                    throw new InvalidOperationException(
                        $"Cargo '{request.CargoNome}' não existe no PGR da obra '{obra!.Nome}' — o RH precisa ajustar o cargo de '{request.Nome}' no G-RH para uma função do PGR.");
                _logger.LogWarning("G-RH: cargo '{Cargo}' fora do PGR da obra {ObraId}; trabalhador {TrabalhadorId} mantém a função atual.",
                    request.CargoNome, obra!.Id, trabalhador.Id);
            }
            else
            {
                funcao = new Funcao { Nome = request.CargoNome };
                _db.Funcoes.Add(funcao);
            }
        }

        var obraAnteriorId = trabalhador?.ObraId;
        var funcaoAnteriorId = trabalhador?.FuncaoId;
        var estavaDesligado = trabalhador is not null && (!trabalhador.Ativo || trabalhador.Situacao == SituacaoTrabalhador.Desligado);
        var ehNovo = trabalhador is null;
        if (trabalhador is null)
        {
            if (obra is null)
                throw new InvalidOperationException(
                    $"Obra '{request.ObraNome}' não encontrada no SST — não é possível criar o trabalhador '{request.Nome}' vindo do G-RH sem uma obra correspondente.");

            trabalhador = new Trabalhador
            {
                ObraId = obra.Id,
                FuncaoId = funcao!.Id,
                Nome = request.Nome,
                Matricula = request.Matricula,
                Cpf = request.Cpf,
                DataAdmissao = request.DataAdmissao,
                DataDemissao = request.DataDemissao,
            };
            _db.Trabalhadores.Add(trabalhador);
        }
        else
        {
            trabalhador.Ativo = true; // reativa se veio de um soft-delete local
            if (funcao is not null) trabalhador.FuncaoId = funcao.Id;
            trabalhador.Nome = request.Nome;
            trabalhador.Matricula = request.Matricula;
            trabalhador.DataAdmissao = request.DataAdmissao;
            trabalhador.DataDemissao = request.DataDemissao;
            if (obra is not null) trabalhador.ObraId = obra.Id;
        }

        trabalhador.CboCodigo = CboDoTrabalhador.Normalizar(request.CargoCboCodigo);
        trabalhador.Pis = request.Pis;
        trabalhador.Ctps = request.Ctps;
        trabalhador.DataNascimento = request.DataNascimento;
        trabalhador.NomeMae = request.NomeMae;
        trabalhador.Endereco = request.Endereco;
        trabalhador.Municipio = request.Municipio;
        trabalhador.Uf = request.Uf;
        trabalhador.Cep = request.Cep;
        trabalhador.Salario = request.Salario;
        trabalhador.Situacao = request.Situacao;
        trabalhador.DataFimExperiencia1 = request.DataFimExperiencia1;
        trabalhador.DataFimExperiencia2 = request.DataFimExperiencia2;
        trabalhador.TamanhoBlusaEpi = request.TamanhoBlusaEpi;
        trabalhador.TamanhoCalcaEpi = request.TamanhoCalcaEpi;
        trabalhador.TamanhoCalcadoEpi = request.TamanhoCalcadoEpi;

        // Desligado reflete em Ativo (mesmo comportamento visual de soft-delete manual já usado no
        // resto do sistema) — Ativo/Afastado continuam visíveis normalmente.
        if (request.Situacao == SituacaoTrabalhador.Desligado)
            trabalhador.Ativo = false;

        if (funcaoAnteriorId is { } funcaoAnterior)
            HistoricoFuncao.Registrar(_db, trabalhador.Id, funcaoAnterior, trabalhador.FuncaoId);

        await TratamentoCpfDuplicado.SalvarAsync(_db, ct);

        if (request.Situacao == SituacaoTrabalhador.Desligado)
            await RemocaoBiometriaDesligamento.TentarAsync(_db, _facial, _logger, trabalhador.Id, ct);
        else if (_facial is not null && obraAnteriorId is { } anterior && anterior != trabalhador.ObraId && trabalhador.AzureFacePersonId is not null)
            await RealocacaoCadastroFacial.TentarAsync(_facial, _logger, trabalhador.Id, anterior, ct);

        // A carga do G-RH roda de novo a cada ciclo para todos os colaboradores: o plano de integração só
        // reage ao que de fato mudou, senão cada ciclo reabriria planos e repetiria os avisos no Teams.
        if (_planoIntegracao is not null)
        {
            var desligadoAgora = request.Situacao == SituacaoTrabalhador.Desligado;
            MotivoPlanoIntegracao? motivo = desligadoAgora ? null
                : ehNovo || estavaDesligado
                    ? (PlanoIntegracaoService.AdmissaoRecente(request.DataAdmissao) ? MotivoPlanoIntegracao.Admissao : null)
                : funcaoAnteriorId != trabalhador.FuncaoId ? MotivoPlanoIntegracao.TrocaFuncao
                : obraAnteriorId != trabalhador.ObraId ? MotivoPlanoIntegracao.TransferenciaObra
                : null;
            if (motivo is not null || (desligadoAgora && !estavaDesligado))
                await _planoIntegracao.SincronizarAsync(trabalhador.Id, motivo, ct);
        }
        return trabalhador.Id;
    }

    private static string NormalizarNomeObra(string nome)
    {
        var semAcento = nome.Trim().Normalize(NormalizationForm.FormD);
        var apenasBase = new string(semAcento
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray());
        return apenasBase.ToUpperInvariant();
    }
}
