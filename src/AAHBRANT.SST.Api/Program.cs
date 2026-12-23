using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Api.Middlewares;
using AAHBRANT.SST.Application;
using AAHBRANT.SST.Infrastructure;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Persistencia.Seed;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);
ConfiguracaoAutenticacao.Validar(builder.Configuration, builder.Environment.IsDevelopment());

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<AAHBRANT.SST.Infrastructure.LeituraIa.LeituraIaBackgroundService>();
// Releitura com IA do nº do certificado anexado sem número (18/12/2026).
builder.Services.AddHostedService<AAHBRANT.SST.Infrastructure.LeituraIa.ReleituraCertificadoBackgroundService>();
builder.Services.AddHostedService<AAHBRANT.SST.Infrastructure.LeituraIa.ParecerImpactoPcmsoBackgroundService>();
// Conferência noturna dos grupos do reconhecimento facial (modelo, grupo ausente e vínculos quebrados).
builder.Services.AddHostedService<AAHBRANT.SST.Infrastructure.Assinatura.MigracaoModeloFacialBackgroundService>();
// Guardião do grupo facial: atende na hora os pedidos de conferência feitos por falhas suspeitas.
builder.Services.AddHostedService<AAHBRANT.SST.Infrastructure.Assinatura.ReparoGrupoFacialBackgroundService>();
// Cifra as fotos biométricas gravadas antes da criptografia (LGPD, 12/10). Termina sozinha quando não sobra nada.
builder.Services.AddHostedService<AAHBRANT.SST.Infrastructure.Seguranca.CriptografiaFotosBackgroundService>();
// Prazo de guarda das fotos de evidência: desligado até configurar Lgpd:DiasRetencaoFotosEvidencia.
builder.Services.AddHostedService<AAHBRANT.SST.Infrastructure.Seguranca.RetencaoFotosBiometricasBackgroundService>();
// Envio das NCs com obra ao G-QUALI (espelho). Desligado sem a seção GQuali.
builder.Services.AddHostedService<AAHBRANT.SST.Infrastructure.Integracao.GQuali.EnvioNcGQualiService>();

// Autenticação Entra ID: só é ativada se a seção "AzureAd" estiver configurada com um
// App Registration real (TenantId/ClientId). Provisionamento desse recurso no Azure
// depende de confirmação explícita do usuário — até lá, a API roda localmente sem auth.
var azureAdSection = builder.Configuration.GetSection("AzureAd");
var autenticacaoEntraIdHabilitada = azureAdSection.Exists() && !string.IsNullOrWhiteSpace(azureAdSection["TenantId"]);
if (autenticacaoEntraIdHabilitada)
{
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddMicrosoftIdentityWebApi(azureAdSection);

    // Sem isso, o ASP.NET Core renomeia claims curtas do token ("oid", "sub") para URIs longas
    // (ClaimTypes.*) por padrão, então VinculoAzureAdMiddleware.FindFirst("oid") nunca encontra
    // nada e cai no fallback (sub), que não é GUID e estoura a coluna AzureAdObjectId (nvarchar(36)) —
    // descoberto ao vivo: toda request autenticada quebrava com DbUpdateException/truncation.
    builder.Services.Configure<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(
        JwtBearerDefaults.AuthenticationScheme,
        options => options.MapInboundClaims = false);
}

// Enforcement real de autorização (estrutura pronta — ver docs/RBAC-Matrix.md §4, camada 1). Qualquer
// [Authorize(Policy = "modulo:acao")] nos controllers é resolvido dinamicamente como um Permissao.Codigo
// pelo PermissaoAuthorizationHandler. Registrado SEMPRE (não só quando autenticacaoEntraIdHabilitada),
// porque o ASP.NET Core já registra por padrão um provider/serviço de autorização mínimos mesmo sem
// AddAuthorization() explícito (necessário para o [Authorize] funcionar em minimal hosting) — descoberto
// testando ao vivo: sem substituir o provider default, qualquer nome de policy desconhecido lança
// InvalidOperationException por request, mesmo com o Entra ID desligado. O próprio PermissaoAuthorizationHandler
// checa a mesma flag internamente e libera (Succeed) sem checagem real enquanto o TenantId não existir,
// então nada muda no comportamento observável da API hoje — só passa a existir a estrutura.
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissaoAuthorizationPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissaoAuthorizationHandler>();
builder.Services.Configure<CamerasPilotoOptions>(builder.Configuration.GetSection("Cameras"));
builder.Services.AddScoped<IUsuarioAtualResolver, UsuarioAtualResolver>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AAHBRANT.SST.Application.Common.Interfaces.ITokenAcessoUsuario, AAHBRANT.SST.Api.Autorizacao.TokenAcessoUsuarioHttp>();
builder.Services.AddScoped<AAHBRANT.SST.Application.Common.Interfaces.IClienteIpProvider, ClienteIpProvider>();
builder.Services.AddScoped<AAHBRANT.SST.Application.Common.Seguranca.IPermissaoUsuarioAtual, PermissaoUsuarioAtual>();
// ICurrentUserService (camada 3 do RBAC) é registrado em AddInfrastructure — ver EscopoPorObraMiddleware.

builder.Services.AddControllers();

// Limite de requisições nas rotas sem login (12/10): o agente do leitor (autenticado só pelo segredo no
// corpo) e as páginas públicas de validação/identificação. Sem isso dava para tentar segredos ou tokens
// sem parar. Por IP, janela de 1 minuto; os valores cobrem com folga o uso normal (o agente sincroniza a
// cada 2 min; uma obra inteira escaneando QR atrás do mesmo IP).
builder.Services.AddRateLimiter(opcoes =>
{
    opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    static string ChaveIp(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "sem-ip";
    opcoes.AddPolicy("agente-anonimo", c => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(ChaveIp(c),
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    // Agente de câmeras da obra, camada 1: por IP, para TODA chamada da rota (inclusive sem segredo ou com GUID aleatório, que
    // a partição por agenteId deixava escapar). ChaveIp usa o IP já resolvido por UseForwardedHeaders (o último valor de
    // X-Forwarded-For, o do ingress do Container Apps), o mesmo critério das outras policies. A obra inteira sai por um IP
    // só: ~6 câmeras a 1 quadro a cada 2 s (180/min) mais a drenagem da fila guardada sem internet; 900/min dá folga.
    // A camada 2, por agente e só para agente autenticado, é o LimitadorAgenteCamera (chamado dentro do controller).
    opcoes.AddPolicy("agente-camera-ip", c => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(ChaveIp(c),
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 900, Window = TimeSpan.FromMinutes(1) }));
    // Câmera ao vivo, rotas do agente (quadros e falha): por IP e SEPARADO do da análise, para a transmissão não consumir a cota
    // dos quadros de EPI. Uma obra a 2 câmeras x 5 q/s (o máximo configurável) = 600/min; 900/min dá folga para a reconexão.
    opcoes.AddPolicy("agente-camera-aovivo", c => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(ChaveIp(c),
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 900, Window = TimeSpan.FromMinutes(1) }));
    opcoes.AddPolicy("publico", c => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(ChaveIp(c),
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddSingleton<AAHBRANT.SST.Api.Autorizacao.LimitadorAgenteCamera>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

const string PoliticaCorsDev = "TeamsTabDev";
// Câmera ao vivo: a tela lê estes cabeçalhos da resposta da imagem (sem expô-los, o navegador os esconde em chamada entre origens).
string[] CabecalhosQuadroAoVivo = ["X-Quadro-Sequencia", "X-Capturado-Em"];
const string PoliticaCorsProd = "TeamsTabProd";
var origemPermitidaProd = builder.Configuration["Cors:AllowedOrigin"];
builder.Services.AddCors(options =>
{
    options.AddPolicy(PoliticaCorsDev, policy =>
        // Qualquer porta em localhost é aceita em dev porque o Vite muda de porta
        // automaticamente quando a 5173 já está em uso (ex.: múltiplas sessões).
        policy.SetIsOriginAllowed(origin => new Uri(origin).Host == "localhost")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders(CabecalhosQuadroAoVivo));

    if (!string.IsNullOrWhiteSpace(origemPermitidaProd))
    {
        options.AddPolicy(PoliticaCorsProd, policy =>
            policy.WithOrigins(origemPermitidaProd)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .WithExposedHeaders(CabecalhosQuadroAoVivo));
    }
});

// IP do cliente para a trilha de assinatura (evidência jurídica). A API recebe tráfego direto do
// ingress do Azure Container Apps (um único proxy), que ACRESCENTA o IP real ao final de
// X-Forwarded-For. Com ForwardLimit = 1 o ASP.NET usa só esse último valor e ignora o que o cliente
// tenha enviado antes dele. A rede do ingress não é fixa, então KnownNetworks/KnownProxies são
// esvaziados — seguro apenas porque a API não é exposta sem esse ingress. Auditoria 06/10/2026 (M3).
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(opcoes =>
{
    opcoes.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
        | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    opcoes.ForwardLimit = 1;
    opcoes.KnownNetworks.Clear();
    opcoes.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();

app.UseMiddleware<TratamentoDeExcecaoMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseCors(PoliticaCorsDev);
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
    if (!string.IsNullOrWhiteSpace(origemPermitidaProd))
    {
        app.UseCors(PoliticaCorsProd);
    }
}

if (autenticacaoEntraIdHabilitada)
{
    app.UseAuthentication();
    app.UseMiddleware<VinculoAzureAdMiddleware>();
    app.UseAuthorization();
}

// Depois da autenticação, antes de qualquer controller: resolve o escopo por obra do usuário da
// requisição (camada 3 do RBAC — ver SstDbContext) para que o filtro global já esteja pronto
// quando o primeiro DbSet for consultado.
app.UseMiddleware<EscopoPorObraMiddleware>();

// Depois da autenticação de propósito: a chave de idempotência (sincronização offline) só deve
// devolver uma resposta em cache para quem já passou pelo crivo de auth da requisição original —
// caso contrário um Idempotency-Key adivinhado (improvável, é um GUID, mas por princípio) poderia
// vazar a resposta de outro usuário sem autenticação nenhuma.
app.UseMiddleware<IdempotenciaMiddleware>();

app.UseRateLimiter();

// Aplica migrations pendentes automaticamente no start — antes não existia isso no código
// (schema do banco de homologação era atualizado manualmente a cada nova migration).
using (var escopoMigracao = app.Services.CreateScope())
{
    var db = escopoMigracao.ServiceProvider.GetRequiredService<SstDbContext>();
    await db.Database.MigrateAsync();
}

await RbacSeeder.ExecutarAsync(app.Services);
await CpfLgpdBackfillSeeder.ExecutarAsync(app.Services);
await RegraAlertaSeeder.ExecutarAsync(app.Services);
await DocumentoExigidoEmpresaSeeder.ExecutarAsync(app.Services);
await ChecklistAlojamentoSeeder.ExecutarAsync(app.Services);
await ChecklistVeiculoSeeder.ExecutarAsync(app.Services);
await TemasInspecaoPadraoSeeder.ExecutarAsync(app.Services);
await ModelosInspecaoInterCementSeeder.ExecutarAsync(app.Services);
await ConfiguracaoAlojamentoSeeder.ExecutarAsync(app.Services);
await MateriaisApoioSeeder.ExecutarAsync(app.Services);
await ObraDadosEnquadramentoSeeder.ExecutarAsync(app.Services);
await PreparacaoOsPgrSeeder.ExecutarAsync(app.Services);
await RequisitosLegaisNrSeeder.ExecutarAsync(app.Services);
await RegrasCursoObrigatorioSeeder.ExecutarAsync(app.Services);
await CapacetesCatalogoSeeder.ExecutarAsync(app.Services);
await NovidadesSeeder.ExecutarAsync(app.Services);
await EnviosAutomaticosSeeder.ExecutarAsync(app.Services);
await TabelaCboSeeder.ExecutarAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    await MockObraSeeder.ExecutarAsync(app.Services);
}

app.MapControllers();

app.Run();
