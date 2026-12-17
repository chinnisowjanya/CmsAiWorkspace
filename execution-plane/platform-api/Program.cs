using System.Globalization;
using EodbFactory.Agents;
using EodbFactory.AiEngineering;
using EodbFactory.IntegrationEngineering;
using EodbFactory.Api;
using EodbFactory.DocumentIntelligence;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Generation;
using EodbFactory.Infrastructure;
using EodbFactory.Context;
using EodbFactory.Knowledge;
using EodbFactory.Mcp;
using EodbFactory.Orchestration;
using EodbFactory.Requirements;
using EodbFactory.SourceIntelligence;
using EodbFactory.TechnologyPacks;
using EodbFactory.Validation;
using AgentDefinition = EodbFactory.Domain.AgentDefinition;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);
FactoryPaths.Initialize(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection("AI"));
var databasePath = FactoryPaths.Combine(builder.Configuration["Factory:DatabasePath"], "data/factory.db");
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
var connectionString = builder.Configuration.GetConnectionString("Factory");
builder.Services.AddDbContext<FactoryDbContext>(options =>
{
    if (!string.IsNullOrWhiteSpace(connectionString) &&
        connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase))
    {
        options.UseNpgsql(connectionString);
    }
    else if (!string.IsNullOrWhiteSpace(connectionString))
    {
        options.UseSqlite(connectionString);
    }
    else
    {
        options.UseSqlite($"Data Source={databasePath}");
    }
});

builder.Services.AddScoped<IFactoryStore, FactoryStore>();
var moduleCatalogPath = FactoryPaths.Combine(builder.Configuration["Factory:ModuleCatalogPath"], "knowledge-base/eodb-module-catalog.json");
var moduleCatalog = ModuleCatalog.Load(moduleCatalogPath);
builder.Services.AddSingleton<IModuleCatalog>(moduleCatalog);
var domainPackDirectory = FactoryPaths.Combine(builder.Configuration["Factory:DomainPackPath"], "domains");
var domainPacks = DomainPackLoader.LoadDirectory(domainPackDirectory, FactoryPaths.Root, moduleCatalog);
var eodbPack = domainPacks.Require(EodbDomainPack.DomainId, EodbDomainPack.Version);
var declaredCatalog = Path.GetFullPath(Path.Combine(FactoryPaths.Root, eodbPack.Manifest.ModuleCatalogPath));
if (!declaredCatalog.Equals(Path.GetFullPath(moduleCatalogPath), StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("The eodb domain pack catalogue path does not match Factory:ModuleCatalogPath.");
}

builder.Services.AddSingleton<IDomainPackRegistry>(domainPacks);
var technologyPackDirectory = FactoryPaths.Combine(builder.Configuration["Factory:TechnologyPackPath"], "technology-packs");
var technologyPacks = TechnologyPackLoader.LoadDirectory(technologyPackDirectory, FactoryPaths.Root);
_ = technologyPacks.Require(DotNetTechnologyPack.TechnologyId, DotNetTechnologyPack.Version);
builder.Services.AddSingleton<ITechnologyPackRegistry>(technologyPacks);
builder.Services.AddSingleton<ITechnologyCompatibilityService, TechnologyCompatibilityService>();
builder.Services.AddSingleton<IIntegrationCapabilityRegistry, IntegrationCapabilityRegistry>();
builder.Services.AddSingleton<IIntegrationRequirementDiscoverer, IntegrationRequirementDiscoverer>();
builder.Services.AddSingleton<IIntegrationPlanner, IntegrationPlanner>();
builder.Services.AddSingleton<IIntegrationGenerator, IntegrationGenerator>();
builder.Services.AddSingleton<IIntegrationValidator, IntegrationValidator>();
builder.Services.AddSingleton<IArchitecturePlanner>(sp => new ArchitecturePlanner(
    sp.GetRequiredService<ITechnologyPackRegistry>(),
    sp.GetRequiredService<IDomainPackRegistry>(),
    sp.GetRequiredService<ITechnologyCompatibilityService>(),
    sp.GetRequiredService<IIntegrationPlanner>()));
builder.Services.AddSingleton<IValidationReporter, ValidationReporter>();
builder.Services.AddSingleton(DiscoveryConfiguration.Read(builder.Configuration));
var contextBudget = new ContextBudgetOptions();
builder.Configuration.GetSection("Context").Bind(contextBudget);
contextBudget.EnsureValid();
builder.Services.AddSingleton(contextBudget);
builder.Services.AddSingleton<ISourceManifest>(_ => FileSourceManifest.Load(FactoryPaths.Combine(builder.Configuration["Factory:SourceManifestPath"], "source-applications/manifest.json")));
builder.Services.AddSingleton(AgentCatalogLoader.Load(FactoryPaths.Combine(builder.Configuration["Factory:AgentDefinitionsPath"], "execution-plane/agents/definitions/agents.json")));
builder.Services.AddScoped<IKnowledgeSearch, HybridKnowledgeSearch>();
builder.Services.AddScoped<ICSharpParser, CSharpSyntaxIndexer>();
builder.Services.AddScoped<ISourceIndexer, SourceCorpusIndexer>();
builder.Services.AddScoped<IDocumentIntelligence, DocumentExtractor>();
builder.Services.AddScoped<IRequirementExtractor, RequirementTextExtractor>();
builder.Services.AddScoped<IRequirementPipeline, RequirementPipeline>();
builder.Services.AddSingleton<IDomainDetector, EodbFactory.DomainDiscovery.DomainDetector>();
builder.Services.AddScoped<IDomainDiscoveryStore, DomainDiscoveryStore>();
builder.Services.AddScoped<IDomainDiscoveryService, EodbFactory.DomainDiscovery.DomainDiscoveryService>();
builder.Services.AddScoped<IContextAssembler, ContextAssembler>();
builder.Services.AddScoped<IKnowledgeIngestion, KnowledgeIngestionService>();
var generatedRoot = FactoryPaths.Combine(builder.Configuration["Factory:GeneratedProjectsPath"], "generated-projects");
Directory.CreateDirectory(generatedRoot);
builder.Services.AddScoped<IProjectGenerator>(_ => new ProjectGenerator(generatedRoot));
builder.Services.AddScoped<IScaffoldGenerationAdmission, ScaffoldGenerationAdmission>();
builder.Services.AddScoped<IGenericApplicationScaffoldGenerator, GenericDotNetScaffoldGenerator>();
builder.Services.AddSingleton(new AiEngineeringOptions());
builder.Services.AddSingleton<IAgentContractValidator, AgentContractValidator>();
builder.Services.AddSingleton<IGenerationPlanBuilder, GenerationPlanBuilder>();
builder.Services.AddSingleton<ICodeReviewService, CodeReviewService>();
builder.Services.AddSingleton<ISelfCorrectionEngine, SelfCorrectionEngine>();
builder.Services.AddSingleton<IEngineeringCollaborationService, EngineeringCollaborationService>();
builder.Services.AddScoped<IModelRouter>(sp =>
{
    var ai = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiOptions>>().Value;
    return new ModelRouter(ai.Provider, ai.OpenAI.Model, ai.Anthropic.Model);
});
builder.Services.AddHttpClient<OpenAiChatProvider>();
builder.Services.AddHttpClient<AnthropicMessagesProvider>();
builder.Services.AddSingleton<MockAIModelProvider>();
builder.Services.AddSingleton<AiGate>();
builder.Services.AddScoped<IAIModelProvider, ResilientModelProvider>();
builder.Services.AddScoped<IAgentRuntime>(sp => new AgentRuntime(
    sp.GetRequiredService<IReadOnlyList<AgentDefinition>>(),
    sp.GetRequiredService<IFactoryStore>(),
    sp.GetRequiredService<IRequirementPipeline>(),
    sp.GetRequiredService<IKnowledgeSearch>(),
    sp.GetRequiredService<IModuleCatalog>(),
    sp.GetRequiredService<IProjectGenerator>(),
    sp.GetRequiredService<IGenericApplicationScaffoldGenerator>(),
    sp.GetRequiredService<IAIModelProvider>(),
    sp.GetRequiredService<IDomainDiscoveryService>(),
    sp.GetRequiredService<IContextAssembler>(),
    sp.GetRequiredService<IKnowledgeIngestion>(),
    sp.GetRequiredService<ITechnologyPackRegistry>(),
    sp.GetRequiredService<ITechnologyCompatibilityService>(),
    sp.GetRequiredService<IArchitecturePlanner>(),
    sp.GetRequiredService<IValidationReporter>(),
    sp.GetRequiredService<ICodeReviewService>(),
    sp.GetRequiredService<ISelfCorrectionEngine>(),
    sp.GetRequiredService<IGenerationPlanBuilder>(),
    sp.GetRequiredService<AiEngineeringOptions>(),
    generatedRoot,
    sp.GetRequiredService<ContextBudgetOptions>()));
builder.Services.AddSingleton<IOrchestrator, Orchestrator>();
builder.Services.AddScoped<IMcpHost>(sp => new McpHost(
    sp.GetRequiredService<IKnowledgeSearch>(),
    sp.GetRequiredService<IModuleCatalog>(),
    sp.GetRequiredService<IRequirementPipeline>(),
    sp.GetRequiredService<IFactoryStore>(),
    sp.GetRequiredService<IProjectGenerator>(),
    sp.GetRequiredService<ISourceIndexer>(),
    generatedRoot));

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "EODB Software Factory", Version = "v1" });
});
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database")
    .AddCheck<AgentCatalogHealthCheck>("agents");
builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddAspNetCoreInstrumentation());

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var database = scope.ServiceProvider.GetRequiredService<FactoryDbContext>();
    await database.Database.EnsureCreatedAsync();
    await RequirementStatementSchema.ApplyAsync(database, CancellationToken.None);
    await RequirementClassificationSchema.ApplyAsync(database, CancellationToken.None);
    await DomainDiscoverySchema.ApplyAsync(database, CancellationToken.None);
    await KnowledgeChunkSchema.ApplyAsync(database, CancellationToken.None);
    await ValidationApprovalSchema.ApplyAsync(database, CancellationToken.None);
    await AiEngineeringSchema.ApplyAsync(database, CancellationToken.None);
    await IntegrationEngineeringSchema.ApplyAsync(database, CancellationToken.None);
    var ingestion = scope.ServiceProvider.GetRequiredService<IKnowledgeIngestion>();
    await DomainPackKnowledgeSeeder.SeedAsync(ingestion, domainPacks, FactoryPaths.Root, CancellationToken.None);
}

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
    var error = feature?.Error;
    context.Response.StatusCode = error is InvalidOperationException or ArgumentException or FileNotFoundException
        ? StatusCodes.Status400BadRequest
        : StatusCodes.Status500InternalServerError;
    context.Response.ContentType = "application/json";
    await context.Response.WriteAsJsonAsync(new { error = error?.Message ?? "Request failed." });
}));
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.MapHealthChecks("/health");
app.Run();

public partial class Program;

static class DiscoveryConfiguration
{
    public static DomainDiscoveryOptions Read(IConfiguration configuration)
    {
        var section = configuration.GetSection(DomainDiscoveryOptions.SectionName);
        var options = new DomainDiscoveryOptions
        {
            ConfirmationThreshold = ReadUnitInterval(section, "ConfirmationThreshold", 0.75),
            AlternativeMargin = ReadUnitInterval(section, "AlternativeMargin", 0.10)
        };
        options.EnsureValid();
        return options;
    }

    private static double ReadUnitInterval(IConfigurationSection section, string key, double fallback)
    {
        var text = section[key];
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            throw new InvalidOperationException($"DomainDiscovery:{key} value '{text}' is not a number.");
        }

        return value;
    }
}

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly IServiceScopeFactory _scopes;

    public DatabaseHealthCheck(IServiceScopeFactory scopes) => _scopes = scopes;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FactoryDbContext>();
        var connected = await database.Database.CanConnectAsync(cancellationToken);
        return connected
            ? HealthCheckResult.Healthy("Factory database is reachable.")
            : HealthCheckResult.Unhealthy("Factory database is not reachable.");
    }
}

public sealed class AgentCatalogHealthCheck : IHealthCheck
{
    private readonly IServiceScopeFactory _scopes;

    public AgentCatalogHealthCheck(IServiceScopeFactory scopes) => _scopes = scopes;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var runtime = scope.ServiceProvider.GetRequiredService<IAgentRuntime>();
        var healthy = await runtime.HealthCheckAsync(cancellationToken);
        return healthy
            ? HealthCheckResult.Healthy("16 agent definitions are loaded.")
            : HealthCheckResult.Unhealthy("Agent catalog does not contain 15 definitions.");
    }
}
