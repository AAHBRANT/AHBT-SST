using AAHBRANT.SST.Application.Alertas;
using AAHBRANT.SST.Application.Alertas.Motor;
using AAHBRANT.SST.Application.Common.Behaviors;
using AAHBRANT.SST.Application.Elegibilidade;
using AAHBRANT.SST.Application.Elegibilidade.Rules;
using AAHBRANT.SST.Application.SuporteIa;
using AAHBRANT.SST.Domain.Interfaces;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AAHBRANT.SST.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        services.AddScoped<AAHBRANT.SST.Application.Relatorios.IPublicadorRelatorio, AAHBRANT.SST.Application.Relatorios.PublicadorRelatorioService>();
        services.AddScoped<AAHBRANT.SST.Application.Relatorios.IAvisoFalhaEnvio, AAHBRANT.SST.Application.Relatorios.AvisoFalhaEnvioService>();
        // Em memória e por processo (zera ao reiniciar): limita a releitura do G-RH em falha persistente da lista
        // de presença com o confronto do ponto.
        services.AddSingleton<AAHBRANT.SST.Application.Relatorios.ControleFalhasListaPresenca>();
        services.AddScoped<IEligibilityRule, AsoValidoRule>();
        services.AddScoped<IEligibilityRule, TreinamentoValidoRule>();
        services.AddScoped<IEligibilityRule, AprValidaRule>();
        services.AddScoped<IEligibilityRule, PermissaoTrabalhoValidaRule>();
        services.AddScoped<IEligibilityService, EligibilityService>();

        services.AddScoped<LeituraIa.ProcessadorLeituraIa>();
        services.AddScoped<Treinamentos.NumeroCertificadoIa.LeitorNumeroCertificado>();
        // Envio de documentos aos contatos da obra: e-mail (Graph) real; WhatsApp "em breve" até a API ser contratada.
        services.AddScoped<EnviosDocumento.ICanalEnvio, EnviosDocumento.CanalEnvioEmail>();
        services.AddScoped<EnviosDocumento.ICanalEnvio, EnviosDocumento.CanalEnvioWhatsAppIndisponivel>();
        services.AddScoped<EnviosDocumento.IGeradorPdfOcorrencia, EnviosDocumento.GeradorPdfOcorrencia>();
        services.AddScoped<IAlertaOrigemProvider, AsoAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, TreinamentoAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, ExtintorAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, EquipamentoAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, EpiAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, DocumentoAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, AcaoPlanoAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, AcidenteAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, InspecaoPeriodicaAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, PgrAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, PcmsoAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, ExamesFuncaoAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, CadastroFacialAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, DocumentoEmpresaTerceirizadaAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, TrocaFuncaoSemAsoAlertaProvider>();
        services.AddScoped<IAlertaOrigemProvider, ExigenciaClienteAlertaProvider>();
        services.AddScoped<Obras.Paralisacao.ICalendarioObraAtiva, Obras.Paralisacao.CalendarioObraAtiva>();
        services.AddScoped<IAlertaEngineService, AlertaEngineService>();
        services.AddScoped<ISuporteIaTriagemService, HeuristicaSuporteIaTriagemService>();
        services.AddScoped<ITecnicosSegurancaPorObraService, TecnicosSegurancaPorObraService>();
        services.AddScoped<PlanosIntegracao.IPlanoIntegracaoService, PlanosIntegracao.PlanoIntegracaoService>();
        services.AddScoped<EstoquesEpi.Minimo.IVerificacaoEstoqueMinimoService, EstoquesEpi.Minimo.VerificacaoEstoqueMinimoService>();
        services.AddScoped<Common.Seguranca.IAcessoPorObraService, Common.Seguranca.AcessoPorObraService>();

        return services;
    }
}
