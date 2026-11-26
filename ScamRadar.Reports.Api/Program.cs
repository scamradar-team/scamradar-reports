using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Services;
using ScamRadar.Reports.Api.Validators;
using ScamRadar.Reports.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();

builder.Configuration["ConnectionStrings:ReportsDb"] =
    DatabaseSettings.ResolveConnectionString(builder.Configuration);

builder.Services.AddGrpc();
builder.Services.AddDbContext<ReportsDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("ReportsDb")));
builder.Services.AddSingleton<DomainNormalizer>();
builder.Services.AddSingleton<ReportRequestValidator>();
builder.Services.Configure<ScamRadar.Reports.Api.Security.ReportsSecurityOptions>(options =>
    options.InternalToken = builder.Configuration["REPORTS_INTERNAL_TOKEN"] ?? string.Empty);
builder.Services.AddSingleton<ScamRadar.Reports.Api.Security.ReportsIdentity>();
builder.Services.AddScoped<ReportOutboxDispatcher>();
builder.Services.AddScoped<ReportWorkflow>();
builder.Services.AddHostedService<ReportOutboxWorker>();
builder.Services.Configure<ReportEventPublisherOptions>(options =>
{
    options.Host = builder.Configuration["RABBITMQ_HOST"] ?? string.Empty;
    options.Port = builder.Configuration.GetValue("RABBITMQ_PORT", 5672);
    options.Username = builder.Configuration["RABBITMQ_USER"] ?? string.Empty;
    options.Password = builder.Configuration["RABBITMQ_PASSWORD"] ?? string.Empty;
    options.Exchange = builder.Configuration["RABBITMQ_EXCHANGE"] ?? options.Exchange;
    options.Queue = builder.Configuration["RABBITMQ_QUEUE"] ?? options.Queue;
    options.RoutingKey = builder.Configuration["RABBITMQ_ROUTING_KEY"] ?? options.RoutingKey;
    options.MaxAttempts = builder.Configuration.GetValue("RABBITMQ_MAX_ATTEMPTS", 3);
    options.TimeoutSeconds = builder.Configuration.GetValue("RABBITMQ_TIMEOUT_SECONDS", 5);
    options.RetryDelayMilliseconds = builder.Configuration.GetValue("RABBITMQ_RETRY_DELAY_MS", 200);
});
builder.Services.AddSingleton<IConfirmedMessageTransport, RabbitMqConfirmedMessageTransport>();
builder.Services.AddSingleton<IReportEventPublisher, ReportEventPublisher>();

var app = builder.Build();

if (args.Contains("--migrate-only", StringComparer.Ordinal))
{
    await DatabaseMigrationRunner.ApplyAsync(
        app.Services,
        app.Logger,
        app.Lifetime.ApplicationStopping);
    return;
}

app.MapGrpcService<ReportsService>();
app.MapGrpcService<ReportWorkflowService>();
app.MapGet("/", () => "Communication with gRPC endpoints must be made through a gRPC client.");

app.Run();
