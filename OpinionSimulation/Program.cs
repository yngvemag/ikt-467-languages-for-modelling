using OpinionSimulation.Components;
using OpinionSimulation.Data;
using OpinionSimulation.Logging;
using OpinionSimulation.Services;
using OpinionSimulation.Simulation;
using Radzen;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddRadzenComponents();

// ── Database ────────────────────────────────────────────────────
// Register IDbConnectionFactory — swap SqliteConnectionFactory for another
// implementation here to target a different database engine.
var dbPath = Path.Combine(builder.Environment.ContentRootPath, "opinions.db");
builder.Services.AddSingleton<IDbConnectionFactory>(
    new SqliteConnectionFactory($"Data Source={dbPath}"));

builder.Services.AddSingleton<DatabaseInitializer>();
builder.Services.AddSingleton<IConfigurationRepository, ConfigurationRepository>();
builder.Services.AddSingleton<IRunLogRepository, RunLogRepository>();

// ── Logging ─────────────────────────────────────────────────────
builder.Services.AddSingleton<IRunLogger, SerilogRunLogger>();

// ── Simulation models — scoped (fresh instance per Blazor circuit) ──
builder.Services.AddScoped<IModelRun, DiscreteOpinionModel>();

// ── Orchestrator — scoped ────────────────────────────────────────
builder.Services.AddScoped<SimulationOrchestrator>();

var app = builder.Build();

// Initialize database schema on startup
using (var scope = app.Services.CreateScope())
{
    var init = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await init.InitializeAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
