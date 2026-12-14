using EodbFactory.Agents;
using EodbFactory.Api;
using EodbFactory.DocumentIntelligence;
using EodbFactory.Domain;
using EodbFactory.Generation;
using EodbFactory.Infrastructure;
using EodbFactory.Knowledge;
using EodbFactory.Mcp;
using EodbFactory.Orchestration;
using EodbFactory.Requirements;
using EodbFactory.SourceIntelligence;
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
builder.Services.AddSingleton<IModuleCatalog>(_ => ModuleCatalog.Load(FactoryPaths.Combine(builder.Configuration["Factory:ModuleCatalogPath"], "knowledge-base/eodb-module-catalog.json")));
builder.Services.AddSingleton<ISourceManifest>(_ => FileSourceManifest.Load(FactoryPaths.Combine(builder.Configuration["Factory:SourceManifestPath"], "source-applications/manifest.json")));
builder.Services.AddSingleton(AgentCatalogLoader.Load(FactoryPaths.Combine(builder.Configuration["Factory:AgentDefinitionsPath"], "execution-plane/agents/definitions/agents.json")));
builder.Services.AddScoped<IKnowledgeSearch, HybridKnowledgeSearch>();
builder.Services.AddScoped<ICSharpParser, CSharpSyntaxIndexer>();
builder.Services.AddScoped<ISourceIndexer, SourceCorpusIndexer>();
builder.Services.AddScoped<IDocumentIntelligence, DocumentExtractor>();
builder.Services.AddScoped<IRequirementExtractor, RequirementTextExtractor>();
builder.Services.AddScoped<IRequirementPipeline, RequirementPipeline>();
var generatedRoot = FactoryPaths.Combine(builder.Configuration["Factory:GeneratedProjectsPath"], "generated-projects");
Directory.CreateDirectory(generatedRoot);
builder.Services.AddScoped<IProjectGenerator>(_ => new ProjectGenerator(generatedRoot));
builder.Services.AddHttpClient<OpenAiChatProvider>();
builder.Services.AddHttpClient<AnthropicMessagesProvider>();
builder.Services.AddSingleton<MockAIModelProvider>();
builder.Services.AddSingleton<AiGate>();
builder.Services.AddScoped<IAIModelProvider, ResilientModelProvider>();
builder.Services.AddScoped<IAgentRuntime, AgentRuntime>();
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
            ? HealthCheckResult.Healthy("15 agent definitions are loaded.")
            : HealthCheckResult.Unhealthy("Agent catalog does not contain 15 definitions.");
    }
}
