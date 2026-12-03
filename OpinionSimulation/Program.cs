using OpinionSimulation;
using OpinionSimulation.Components;
using OpinionSimulation.Data;
using OpinionSimulation.Logging;
using OpinionSimulation.Services;
using OpinionSimulation.Simulation;
using Radzen;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Enable static web assets when running with dotnet run outside Development
// (e.g. ASPNETCORE_ENVIRONMENT=Production). Not needed for published output.
builder.WebHost.UseStaticWebAssets();

// ── Global application logger ────────────────────────────────────────────────
var logsDir = Path.Combine(builder.Environment.ContentRootPath, "logs");
Directory.CreateDirectory(logsDir);

builder.Host.UseSerilog((_, lc) => lc
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", Serilog.Events.LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(
        Path.Combine(logsDir, "app-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}"));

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
builder.Services.AddSingleton<DatabaseSeeder>();
builder.Services.AddSingleton<IConfigurationRepository, ConfigurationRepository>();
builder.Services.AddSingleton<IRunLogRepository, RunLogRepository>();
builder.Services.AddSingleton<IExperimentRepository, ExperimentRepository>();

// ── Logging ─────────────────────────────────────────────────────
builder.Services.AddSingleton<IRunLogger, SerilogRunLogger>();

// ── Simulation models — scoped (fresh instance per Blazor circuit) ──
builder.Services.AddScoped<IModelRun, DiscreteOpinionModel>();

// ── Orchestrator — scoped ────────────────────────────────────────
builder.Services.AddScoped<SimulationOrchestrator>();

// ── Experiment runner — scoped ───────────────────────────────────
builder.Services.AddScoped<ExperimentRunner>();


var app = builder.Build();

// Initialize database schema and seed experiments on startup
using (var scope = app.Services.CreateScope())
{
    var init   = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
    await init.InitializeAsync();
    await seeder.SeedAsync();
}

app.UseMiddleware<ExceptionLoggingMiddleware>();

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
