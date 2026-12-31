using AAHBRANT.SST.Application.Aprs;
using AAHBRANT.SST.Application.Acidentes;
using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Cipa;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Dds;
using AAHBRANT.SST.Application.EntregasEpi;
using AAHBRANT.SST.Application.Inspecoes;
using AAHBRANT.SST.Application.PermissoesTrabalho;
using AAHBRANT.SST.Application.SessoesTreinamento;
using AAHBRANT.SST.Application.TagsIdentificacao;
using AAHBRANT.SST.Application.Trabalhadores;
using AAHBRANT.SST.Application.Treinamentos;
using AAHBRANT.SST.Infrastructure.Assinatura;
using AAHBRANT.SST.Infrastructure.Auditoria;
using AAHBRANT.SST.Infrastructure.Documentos;
using AAHBRANT.SST.Infrastructure.Integracao.Bot;
using AAHBRANT.SST.Infrastructure.Integracao.Grh;
using AAHBRANT.SST.Infrastructure.Integracao.SuporteIa;
using AAHBRANT.SST.Infrastructure.Integracao.Telegram;
using AAHBRANT.SST.Infrastructure.Integracao.Teams;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using AAHBRANT.SST.Infrastructure.Trabalhadores;
using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("SstDatabase")
            ?? throw new InvalidOperationException("Connection string 'SstDatabase' não configurada.");

        services.AddDbContext<SstDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<SstDbContext>());
        services.AddScoped<AAHBRANT.SST.Application.IntegracaoGsupri.IIntegracaoGsupriService,
            AAHBRANT.SST.Infrastructure.Integracao.Gsupri.IntegracaoGsupriService>();
        services.AddScoped<AAHBRANT.SST.Application.IntegracaoGsupri.IConfirmacoesMaterialService>(sp =>
            (AAHBRANT.SST.Infrastructure.Integracao.Gsupri.IntegracaoGsupriService)sp.GetRequiredService<AAHBRANT.SST.Application.IntegracaoGsupri.IIntegracaoGsupriService>());
        services.AddScoped<AAHBRANT.SST.Application.IntegracaoGsupri.IObrasGNesisService,
            AAHBRANT.SST.Infrastructure.Integracao.GNesis.ObrasGNesisService>();
        services.AddScoped<AAHBRANT.SST.Application.IntegracaoGsupri.IPedidosGNesisService,
            AAHBRANT.SST.Infrastructure.Integracao.GNesis.PedidosGNesisService>();

        // Precisa estar registrado aqui (não só na Api) — todo composition root que usa
        // SstDbContext depende disso, incluindo o Worker (sem HttpContext/usuário logado; ver
        // CurrentUserService sobre por que o padrão "acesso global" é o correto lá).
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ICpfHashService, CpfHashService>();

        // Chaves de criptografia/hash do CPF (LGPD) — carregadas uma única vez aqui porque o
        // ValueConverter e a IEntityTypeConfiguration são instanciados por reflection pelo EF Core,
        // sem passar por injeção de dependência. Ver CpfCriptografiaConversor.
        var chaveCriptografiaCpf = configuration["Lgpd:ChaveCriptografiaCpfBase64"];
        var chaveHashCpf = configuration["Lgpd:ChaveHashCpfBase64"];
        if (string.IsNullOrWhiteSpace(chaveCriptografiaCpf))
            throw new InvalidOperationException("Configuração 'Lgpd:ChaveCriptografiaCpfBase64' não configurada.");
        if (string.IsNullOrWhiteSpace(chaveHashCpf))
            throw new InvalidOperationException("Configuração 'Lgpd:ChaveHashCpfBase64' não configurada.");
        CpfCriptografiaContexto.Configurar(Convert.FromBase64String(chaveCriptografiaCpf), Convert.FromBase64String(chaveHashCpf));

        // Chave de criptografia do template biométrico (Futronic) — mesmo padrão acima. É uma chave
        // simétrica dedicada (não reaproveita a do CPF) porque também é distribuída, fora de banda,
        // para o AAHBRANT.SST.AgenteBiometria (processo Windows separado, fora deste container/App
        // Service) que precisa descriptografar os templates sincronizados; ver TemplateCacheService.
        var chaveCriptografiaBiometria = configuration["Lgpd:ChaveCriptografiaBiometriaBase64"];
        if (string.IsNullOrWhiteSpace(chaveCriptografiaBiometria))
            throw new InvalidOperationException("Configuração 'Lgpd:ChaveCriptografiaBiometriaBase64' não configurada.");
        TemplateBiometricoCriptografiaContexto.Configurar(Convert.FromBase64String(chaveCriptografiaBiometria));

        // Chave das senhas dos equipamentos de câmera IP: dedicada, e opcional na inicialização (ver CredencialCameraCriptografiaContexto).
        var chaveCredenciaisCamera = configuration["Lgpd:ChaveCriptografiaCredenciaisCameraBase64"];
        if (!string.IsNullOrWhiteSpace(chaveCredenciaisCamera))
            CredencialCameraCriptografiaContexto.Configurar(Convert.FromBase64String(chaveCredenciaisCamera));
        services.AddScoped<AAHBRANT.SST.Application.Cameras.ICredencialCameraCriptografia, CredencialCameraCriptografiaService>();
        services.Configure<AAHBRANT.SST.Application.Cameras.AoVivoCameraOpcoes>(
            configuration.GetSection(AAHBRANT.SST.Application.Cameras.AoVivoCameraOpcoes.Secao));

        services.AddHttpClient();
        services.Configure<AAHBRANT.SST.Application.Integracoes.OpcoesIntegracao>(
            configuration.GetSection(AAHBRANT.SST.Application.Integracoes.OpcoesIntegracao.Secao));
        services.Configure<TelegramSuporteOptions>(configuration.GetSection("Telegram"));
        services.AddScoped<ITelegramSuporteService, TelegramSuporteService>();
        services.AddScoped<ITelegramResumoService, TelegramResumoService>();
        services.AddScoped<ITelegramAlertaService, TelegramAlertaService>();
        services.Configure<Integracao.WhatsApp.WhatsAppOptions>(configuration.GetSection("WhatsApp"));
        services.AddScoped<IWhatsAppService, Integracao.WhatsApp.WhatsAppCloudService>();
        services.Configure<AAHBRANT.SST.Application.Relatorios.Auditoria.AuditoriaAssinaturasOpcoes>(configuration.GetSection("AuditoriaAssinaturas"));
        services.AddSingleton<AAHBRANT.SST.Application.Dds.IImagemResumoDdsService, AAHBRANT.SST.Infrastructure.Documentos.ImagemResumoDdsService>();
        services.AddSingleton<AAHBRANT.SST.Application.Relatorios.IImagemListaPresencaService, AAHBRANT.SST.Infrastructure.Documentos.ImagemListaPresencaService>();
        services.AddSingleton<AAHBRANT.SST.Application.Relatorios.Auditoria.IImagemAuditoriaAssinaturasService, AAHBRANT.SST.Infrastructure.Documentos.ImagemAuditoriaAssinaturasService>();
        services.AddSingleton<AAHBRANT.SST.Application.Relatorios.IImagemAvisoFalhaService, AAHBRANT.SST.Infrastructure.Documentos.ImagemAvisoFalhaService>();
        services.AddScoped<ISuporteIaConfiguracao, SuporteIaConfiguracao>();
        services.Configure<AzureOpenAiOptions>(configuration.GetSection("AzureOpenAI"));
        services.Configure<ClaudeOptions>(configuration.GetSection("Claude"));
        services.AddScoped<AAHBRANT.SST.Application.SuporteIa.ITranscricaoAudioService, AzureOpenAiTranscricaoService>();
        services.AddScoped<ClaudeChatJsonCliente>();
        // Agente de suporte da bola flutuante (Claude Managed Agents, 17/11/2026).
        services.AddSingleton<AAHBRANT.SST.Application.AgenteIa.IAgenteSuporteIa, Integracao.AgenteIa.AnthropicAgenteSuporteIa>();
        services.Configure<Integracao.AgenteIa.AgenteAssinaturaOptions>(configuration.GetSection("AgenteAssinatura"));
        services.AddSingleton<AAHBRANT.SST.Application.Assinatura.IAgenteAssinaturaDisparador, Integracao.AgenteIa.AnthropicAgenteAssinaturaDisparador>();
        // "Ouvir" do SST IA com voz neural do Azure (19/11/2026). Sem AzureSpeech:ApiKey o app usa a voz do aparelho.
        services.Configure<Integracao.AgenteIa.AzureSpeechOptions>(configuration.GetSection("AzureSpeech"));
        services.AddHttpClient(Integracao.AgenteIa.AzureSpeechSinteseVoz.NomeCliente, c => c.Timeout = TimeSpan.FromSeconds(30));
        services.AddScoped<AAHBRANT.SST.Application.AgenteIa.ISinteseVoz, Integracao.AgenteIa.AzureSpeechSinteseVoz>();
        services.AddScoped<AAHBRANT.SST.Application.Cameras.IAnalisadorEpiImagem, AAHBRANT.SST.Infrastructure.Integracao.Cameras.ClaudeAnalisadorEpiImagem>();
        // Leitura de PGR/PCMSO com IA (10/10/2026). O consumidor da fila (LeituraIaBackgroundService) é
        // registrado só na Api.
        services.AddSingleton<LeituraIa.FilaLeituraIa>();
        services.AddSingleton<AAHBRANT.SST.Application.LeituraIa.IFilaLeituraIa>(sp => sp.GetRequiredService<LeituraIa.FilaLeituraIa>());
        services.AddSingleton<LeituraIa.FilaReleituraCertificado>();
        services.AddSingleton<AAHBRANT.SST.Application.Treinamentos.NumeroCertificadoIa.IFilaReleituraCertificado>(sp => sp.GetRequiredService<LeituraIa.FilaReleituraCertificado>());
        services.AddScoped<AAHBRANT.SST.Application.LeituraIa.IExtratorTextoPdf, LeituraIa.PdfPigExtratorTexto>();
        services.AddScoped<AAHBRANT.SST.Application.LeituraIa.IOcrPaginasPdf, LeituraIa.AzureOpenAiOcrPaginasPdf>();
        services.AddScoped<AAHBRANT.SST.Application.LeituraIa.ILeitorDocumentoSstIa, LeituraIa.AzureOpenAiLeitorDocumentoSst>();
        services.AddScoped<AAHBRANT.SST.Application.LeituraIa.ILeitorCabecalhoDocumentoIa, LeituraIa.AzureOpenAiLeitorDocumentoSst>();
        services.AddScoped<AAHBRANT.SST.Application.LeituraIa.ILeitorContratoTerceirizadoIa, LeituraIa.AzureOpenAiLeitorDocumentoSst>();
        services.AddScoped<AAHBRANT.SST.Application.LeituraIa.IClassificadorDocumentoTerceirizadoIa, LeituraIa.ClaudeClassificadorDocumentoTerceirizado>();
        // Analista de Documentação de Terceirizados (17/12/2026): parecer Apta / Não apta da empresa.
        services.AddScoped<AAHBRANT.SST.Application.Terceirizados.Analista.IAnalistaDocumentacaoIa, LeituraIa.ClaudeAnalistaDocumentacao>();
        // Certificado de treinamento lido pela IA e endireitado (07/11/2026).
        services.AddScoped<AAHBRANT.SST.Application.Treinamentos.LeituraCertificado.ILeitorCertificadoIa, LeituraIa.ClaudeLeitorCertificado>();
        services.AddScoped<AAHBRANT.SST.Application.Treinamentos.LeituraCertificado.IProcessadorArquivoCertificado, LeituraIa.ProcessadorArquivoCertificado>();
        services.AddScoped<AAHBRANT.SST.Application.SuporteIa.IClassificadorRelatoSuporteIa, AzureOpenAiClassificadorRelato>();
        services.AddScoped<AAHBRANT.SST.Application.Acidentes.RelatoIa.IClassificadorRelatoOcorrencia, AzureOpenAiClassificadorOcorrencia>();
        services.AddScoped<AAHBRANT.SST.Application.Acidentes.RelatoIa.IAnalistaPlanoOcorrencia, AzureOpenAiAnalistaPlanoOcorrencia>();
        services.AddScoped<AAHBRANT.SST.Application.Riscos.Medidas.IAnalistaMedidasPrevencao, AzureOpenAiAnalistaMedidasPrevencao>();
        services.AddScoped<AAHBRANT.SST.Application.GeracaoPgr.IGeradorPgrIa, ClaudeGeradorPgr>();
        services.AddScoped<AAHBRANT.SST.Application.GeracaoPgr.IConferenciaEscopoIa, ClaudeConferenciaEscopo>();
        services.AddScoped<AAHBRANT.SST.Application.GeracaoPgr.IExtratorTextoEscopo, AAHBRANT.SST.Infrastructure.GeracaoPgr.ExtratorTextoEscopo>();
        // Revisão do PGR x PCMSO (30/11/2026): parecer da IA em segundo plano. O consumidor da fila
        // (ParecerImpactoPcmsoBackgroundService) é registrado só na Api.
        services.AddScoped<AAHBRANT.SST.Application.EscopoPcmso.IParecerImpactoPcmsoIa, ClaudeParecerImpactoPcmso>();
        services.AddSingleton<LeituraIa.FilaParecerImpactoPcmso>();
        services.AddSingleton<AAHBRANT.SST.Application.EscopoPcmso.IFilaParecerImpactoPcmso>(sp => sp.GetRequiredService<LeituraIa.FilaParecerImpactoPcmso>());
        // Atividades por função na OS: a IA sugere, o Engenheiro de Segurança confirma (10/11/2026). Só Claude.
        services.AddScoped<AAHBRANT.SST.Application.Ghes.AtividadesFuncao.IAnalistaAtividadesFuncao, ClaudeAnalistaAtividadesFuncao>();
        // Mapas do plano de emergência: serviços públicos do OpenStreetMap, que exigem identificar o aplicativo.
        services.Configure<AAHBRANT.SST.Infrastructure.Integracao.Mapas.MapasOptions>(configuration.GetSection("Mapas"));
        services.AddHttpClient<AAHBRANT.SST.Application.GeracaoPgr.IProvedorMapaEmergencia, AAHBRANT.SST.Infrastructure.Integracao.Mapas.OpenStreetMapEmergenciaProvedor>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(40);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("AAHBRANT-SST/1.0");
        });
        services.AddScoped<AAHBRANT.SST.Application.GeracaoPgr.IExtratorTextoEap, GeracaoPgr.ExtratorTextoEap>();
        services.AddScoped<AAHBRANT.SST.Application.Atividades.DetalhesOs.IAnalistaItensAtividadeOs, AzureOpenAiAnalistaItensAtividadeOs>();

        services.AddScoped<IDdsPdfService, DdsPdfService>();
        services.AddScoped<IDdsSemanalPdfService, DdsSemanalPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.Dds.Cronogramas.ICronogramaMensalDdsPdfService, CronogramaMensalDdsPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.Dds.Cronogramas.IEmissorCronogramaMensalDds, EmissorCronogramaMensalDds>();
        services.AddScoped<IPdfMesclador, PdfMesclador>();
        services.AddScoped<IDossieTrabalhadorPdfService, DossieTrabalhadorPdfService>();
        services.AddScoped<ICipaPdfService, CipaPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.EscopoPcmso.IEscopoPcmsoPdfService, EscopoPcmsoPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.GeracaoPgr.IPgrPdfService, PgrPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.EstoquesEpi.Reposicao.ISolicitacaoReposicaoEpiPdfService, SolicitacaoReposicaoEpiPdfService>();
        services.AddScoped<IAprPdfService, AprPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.ExigenciasCliente.IPfacsPdfService, PfacsPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.ExigenciasCliente.IDireitoRecusaPdfService, DireitoRecusaPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.Assinatura.ICertificadoAssinaturasPdfService, CertificadoAssinaturasPdfService>();
        services.AddScoped<IFichaEpiPdfService, EntregaEpiPdfService>();
        services.AddScoped<IPtPdfService, PtPdfService>();
        services.AddScoped<ICertificadoTreinamentoPdfService, CertificadoTreinamentoPdfService>();
        services.AddScoped<IAtaSessaoTreinamentoPdfService, AtaSessaoTreinamentoPdfService>();
        services.AddScoped<IRelatorioFiscalizacaoPdfService, RelatorioFiscalizacaoPdfService>();
        services.AddScoped<IInspecaoPdfService, InspecaoPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.Inspecoes.Adesivo.IAdesivoInspecaoPdfService, AdesivoInspecaoPdfService>();
        services.AddScoped<AAHBRANT.SST.Application.OrdensServico.IOrdemServicoPdfService, OrdemServicoPdfService>();
        services.AddScoped<IInvestigacaoOcorrenciaPdfService, InvestigacaoOcorrenciaPdfService>();
        services.AddScoped<IGeradorNumeroDocumentoService, GeradorNumeroDocumentoService>();

        // Motor de Assinatura Eletrônica (docs/Motor-Assinatura-Eletronica.md §5) — PIN/crachá-QR
        // (CrachaPinAutenticacaoStrategy) e WebAuthn/FIDO2 (Fido2AutenticacaoStrategy) foram removidos
        // do sistema em 31/08 (decisão do usuário: único método de assinatura é a digital via leitor
        // Futronic FS80H, "para não dar conflitos" com métodos alternativos). Ainda em fase de testes
        // (sem nenhuma assinatura real registrada por PIN/WebAuthn), a remoção foi completa: os
        // valores de enum (MetodoAutenticacaoAssinatura.CrachaPin/QrCodePin/WebAuthnCelular,
        // MetodoAutenticacaoObra.CrachaPin/QrCodePin/WebAuthnCelular) e as colunas/tabela de dados
        // (Trabalhador.PinHash, CredenciaisWebAuthn) também foram removidos do schema.
        services.AddScoped<ISegredoDispositivoHasher, SegredoDispositivoHasherService>();
        services.AddScoped<ITemplateBiometricoCriptografia, TemplateBiometricoCriptografiaService>();
        services.AddScoped<IImagemBiometricaCriptografia, ImagemBiometricaCriptografiaService>();
        services.AddScoped<IDispositivoAgenteAutenticador, DispositivoAgenteAutenticador>();
        services.AddScoped<AAHBRANT.SST.Application.Cameras.IAgenteCameraAutenticador, AAHBRANT.SST.Application.Cameras.AgenteCameraAutenticador>();
        services.AddScoped<IAutenticacaoBiometriaLocalService, FutronicAutenticacaoStrategy>();
        services.AddScoped<IAutenticacaoFacialService, AzureFaceAutenticacaoStrategy>();
        // Guardião do grupo facial (23/11): falha suspeita na identificação pede conferência do grupo da obra.
        services.AddSingleton<FilaReparoGrupoFacial>();
        services.AddSingleton<IFilaReparoGrupoFacial>(sp => sp.GetRequiredService<FilaReparoGrupoFacial>());
        services.AddScoped<IAuditoriaService, AuditoriaService>();
        services.AddScoped<IDocumentoAssinaturaPdfService, DocumentoAssinaturaPdfService>();
        services.Configure<AssinaturaOptions>(configuration.GetSection("Assinatura"));
        services.AddScoped<IQrCodeDocumentoService, QrCodeDocumentoService>();
        services.AddScoped<IQrCodePerfilPublicoService, QrCodePerfilPublicoService>();
        services.AddScoped<Application.Inspecoes.Temas.IEtiquetaItemPdfService, Documentos.EtiquetaItemPdfService>();
        services.AddScoped<IRegistradorAssinaturaService, RegistradorAssinaturaService>();
        services.AddScoped<IRegistradorRastreabilidadeService, RegistradorRastreabilidadeService>();

        // Motor Central de Alertas, Etapa 4 — notificação de "sino" do Teams (Activity Feed) via
        // Microsoft Graph (POST /users/{aadObjectId}/teamwork/sendActivityNotification), sem Bot
        // Framework/Bot Channels Registration. TenantId/ClientId/ClientSecret ficam vazios até o App
        // Registration com a permissão de aplicativo TeamsActivity.Send ser provisionado no Entra ID —
        // ver GraphActivityNotificacaoTeamsService, que lança exceção graciosamente enquanto isso.
        services.Configure<GraphOptions>(configuration.GetSection("Graph"));
        services.AddScoped<INotificacaoTeamsService, GraphActivityNotificacaoTeamsService>();
        services.AddScoped<IEmailService, GraphEmailService>();

        // Integração do Motor de Alertas com o Calendário do Teams (docs/superpowers/specs/
        // 2026-08-28-calendario-teams-design.md) — mesmo App Registration/GraphOptions do Activity
        // Feed acima, faltando apenas a permissão de aplicativo Calendars.ReadWrite ser provisionada.
        services.AddScoped<GraphCalendarioTeamsService>();
        services.AddScoped<ICalendarioTeamsService>(sp => sp.GetRequiredService<GraphCalendarioTeamsService>());
        services.AddScoped<IReuniaoTeamsService>(sp => sp.GetRequiredService<GraphCalendarioTeamsService>());

        // Integração G-RH — carga inicial do cadastro de colaboradores (contrato acordado em
        // 2026-09-09, ver ColaboradorGrhClient). ClientSecret fica vazio até o segredo do App
        // Registration ser gerado e provisionado; até lá, ImportarColaboradoresGrhCommand lança
        // exceção graciosamente (mesmo padrão de GraphActivityNotificacaoTeamsService).
        services.Configure<GrhOptions>(configuration.GetSection("Grh"));
        // Envio das NCs ao G-QUALI (fila de saída). Sem a seção "GQuali" preenchida, o serviço não envia nada.
        services.Configure<AAHBRANT.SST.Infrastructure.Integracao.GQuali.GQualiOptions>(configuration.GetSection("GQuali"));
        services.AddScoped<IColaboradorGrhClient, ColaboradorGrhClient>();

        // Integração G-RH — Alojamento e ASO (2026-09-16): o time do G-RH concordou em construir os
        // endpoints HTTP dedicados (mesmo padrão de Colaborador acima), mas não tinha capacidade no
        // momento — decisão provisória do usuário (que administra os dois sistemas) foi ler direto
        // do banco do G-RH via polling (GrhDbPollingService), enquanto isso. AlojamentoGrhClient
        // (HTTP) continua no código pra quando o endpoint deles existir de verdade — só troca a
        // implementação registrada abaixo.
        services.Configure<GrhDbOptions>(configuration.GetSection("GrhDb"));
        services.AddScoped<IAlojamentoGrhClient, AlojamentoGrhDbClient>();
        services.AddScoped<IAsoGrhClient, AsoGrhDbClient>();
        // Ponto (entrada) do G-RH para o confronto com o DDS na Lista de Presença: leitura na hora, por dia,
        // fora do GrhDbPollingService. Só é usado com RelatorioPresenca:ConfrontoPonto:Habilitado=true.
        services.AddScoped<IPontoGrhClient, PontoGrhDbClient>();
        services.Configure<AAHBRANT.SST.Application.Relatorios.ConfrontoPontoOpcoes>(
            configuration.GetSection(AAHBRANT.SST.Application.Relatorios.ConfrontoPontoOpcoes.Secao));
        // 10/12: o GrhDbPollingService saiu daqui. AddInfrastructure é chamado pela Api e pelo Worker, então o polling
        // rodava em todos os processos/réplicas (sincronização duplicada, e-mail repetido). Agora é registrado só no
        // Worker, via AddGrhPolling (Integracao/Grh/GrhRegistro.cs), no mesmo padrão do G-NESIS.

        // Fila de retry para falhas de envio (PROJECT RULES.md §4). Usa Azure Service Bus quando
        // "ServiceBus:ConnectionString" estiver preenchida (recurso provisionado manualmente no
        // Azure); caso contrário, cai para um fallback local em memória — não bloqueia a aplicação
        // nem exige nenhum recurso externo para rodar em desenvolvimento/CI.
        services.Configure<ServiceBusOptions>(configuration.GetSection("ServiceBus"));
        var serviceBusConnectionString = configuration["ServiceBus:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(serviceBusConnectionString))
        {
            services.AddSingleton(sp => new ServiceBusClient(serviceBusConnectionString));
            services.AddSingleton<IFilaNotificacaoTeams, ServiceBusFilaNotificacaoTeams>();
            services.AddHostedService<ServiceBusNotificacaoTeamsProcessor>();
            services.AddSingleton<IFilaCalendarioTeams, ServiceBusFilaCalendarioTeams>();
            services.AddHostedService<ServiceBusCalendarioTeamsProcessor>();

            // Integração G-RH (2026-09-09) — usa o mesmo namespace/connection string do Service Bus
            // acima, só com filas dedicadas ("colaborador-grh"/"acidente-grh"; ver ServiceBusOptions).
            services.AddSingleton<IPublicadorAcidenteGrh, ServiceBusPublicadorAcidenteGrh>();
            services.AddHostedService<ServiceBusColaboradorGrhProcessor>();
            services.AddHostedService<ServiceBusAlojamentoGrhProcessor>();
        }
        else
        {
            services.AddSingleton<InMemoryFilaNotificacaoTeams>();
            services.AddSingleton<IFilaNotificacaoTeams>(sp => sp.GetRequiredService<InMemoryFilaNotificacaoTeams>());
            services.AddHostedService<InMemoryNotificacaoTeamsProcessor>();
            services.AddSingleton<InMemoryFilaCalendarioTeams>();
            services.AddSingleton<IFilaCalendarioTeams>(sp => sp.GetRequiredService<InMemoryFilaCalendarioTeams>());
            services.AddHostedService<InMemoryCalendarioTeamsProcessor>();

            // Sem Service Bus real, não há fila "colaborador-grh" pra consumir (nenhum hosted service
            // registrado) e a publicação de Acidente vira log (ver NoOpPublicadorAcidenteGrh) — evita
            // travar dev local/CI, e evita fingir uma entrega que não aconteceu.
            services.AddSingleton<IPublicadorAcidenteGrh, NoOpPublicadorAcidenteGrh>();
        }

        // Endereço por extenso no carimbo da foto (mesmo padrão do G-QUALI): Azure Maps com a identidade gerenciada
        // (AzureMaps:ClientId). Sem o ClientId o recurso fica desligado e a foto sai só com as coordenadas.
        services.AddMemoryCache();
        var secaoMapas = configuration.GetSection(Geocodificacao.OpcoesAzureMaps.Secao);
        services.AddOptions<Geocodificacao.OpcoesAzureMaps>().Bind(secaoMapas);
        if (!string.IsNullOrWhiteSpace(secaoMapas[nameof(Geocodificacao.OpcoesAzureMaps.ClientId)]))
        {
            services.AddHttpClient(Geocodificacao.AzureMapsGeocodificador.NomeCliente);
            services.TryAddSingleton<Azure.Core.TokenCredential>(_ => new Azure.Identity.DefaultAzureCredential());
            services.AddSingleton<IGeocodificadorReverso, Geocodificacao.AzureMapsGeocodificador>();
        }
        else services.AddSingleton<IGeocodificadorReverso, Geocodificacao.GeocodificadorDesligado>();

        return services;
    }
}
