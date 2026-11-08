using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Services;
using ScamRadar.Reports.Api.Validators;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();

var databaseSettings = DatabaseSettings.FromEnvironment();
builder.Configuration["ConnectionStrings:ScamRadarReportsDb"] = databaseSettings.ToConnectionString();

builder.Services.AddGrpc();
builder.Services.AddSingleton<DomainNormalizer>();
builder.Services.AddSingleton<ReportRequestValidator>();

var app = builder.Build();

app.MapGrpcService<ReportsService>();
app.MapGet("/", () => "Communication with gRPC endpoints must be made through a gRPC client.");

app.Run();
