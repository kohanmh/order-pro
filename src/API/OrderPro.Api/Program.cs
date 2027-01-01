using Asp.Versioning;
using Asp.Versioning.Builder;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using OrderPro.Api.Extensions;
using OrderPro.Api.Middleware;
using OrderPro.Api.Configurations;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Infrastructure;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using Serilog;
using OrderPro.Api.OpenTelemetry;
using OrderPro.BuildingBlocks.Infrastructure.EventBus;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsEnvironment("Local") || builder.Environment.IsEnvironment("Local-stage"))
{
    builder.Configuration.AddUserSecrets<Program>(optional: true);
}

builder.Host.UseSerilog((context, loggerConfig) => loggerConfig.ReadFrom.Configuration(context.Configuration));

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = GlobalExceptionHandler.SetProblemDetailsTraceId);

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.CustomSchemaIds(t => t.FullName?.Replace("+", "."));
});

IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();
builder.Services.AddApplication([.. modules.Select(module => module.ApplicationAssembly)]);

string redisConnectionString = builder.Configuration.GetConnectionString("Cache")!;
string rabbitMqConnectionString = builder.Configuration.GetConnectionString("Queue")!;
var rabbitMqSettings = new RabbitMqSettings(rabbitMqConnectionString);

builder.Configuration.AddModuleConfiguration([.. modules.OrderBy(module => module.ConfigurationOrder).ThenBy(module => module.Name, StringComparer.Ordinal).Select(module => module.Name)], builder.Environment);

if (builder.Environment.IsDevelopment() ||
    builder.Environment.IsEnvironment("Local") ||
    builder.Environment.IsEnvironment("Local-stage"))
{
    builder.Configuration.AddEnvironmentVariables();
    builder.Configuration.AddCommandLine(args);
}

string databaseConnectionString = DbConnectionFactory.GetRequiredConnectionString(builder.Configuration, "ReadDatabase");
_ = DbConnectionFactory.GetRequiredConnectionString(builder.Configuration, "WriteDatabase");
Dictionary<string, IConfiguration> moduleConfigurations = modules.ToDictionary(module => module.Name, module =>
    module.UseExternalConnectionOverrides
        ? builder.Configuration.ForModuleWithExternalConnectionOverrides(module.Name, builder.Environment, args)
        : builder.Configuration.ForModule(module.Name), StringComparer.OrdinalIgnoreCase);

builder.Services.AddInfrastructure(
    DiagnosticsConfig.ServiceName,
    modules.ConfigureModuleConsumers(module => moduleConfigurations[module.Name], redisConnectionString),
    rabbitMqSettings,
    databaseConnectionString,
    redisConnectionString,
    builder.Configuration);

Uri keyCloakHealthUri = builder.Configuration.GetKeyCloakHealthUrl();
builder.Services.AddHealthChecks()
    .AddSqlServer(databaseConnectionString)
    .AddRedis(redisConnectionString)
    .AddRabbitMqHealthCheck(rabbitMqSettings)
    .AddUrlGroup(keyCloakHealthUri);

builder.Services.AddOrderProModules(modules, module => moduleConfigurations[module.Name]);

builder.Services.AddCorsConfiguration(builder.Configuration);
builder.Services.AddRateLimitingConfiguration();

builder.Services.ConfigureOptions<ConfigureSwaggerOptions>();

WebApplication app = builder.Build();
if (app.Environment.IsDevelopment() || app.Environment.EnvironmentName.Contains("Local") || app.Environment.IsEnvironment("Stage"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.EnablePersistAuthorization();
        options.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.None);
    });
}

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Local"))
{
    app.ApplyMigrations(builder.Services);
}
app.UseSerilogRequestLogging();

app.UseExceptionHandler();

app.UseCors("Default");

app.UseAuthentication();

app.UseMiddleware<VisitorStoreSessionMiddleware>();

app.UseAuthorization();

app.UseRateLimiter();

ApiVersionSet apiVersionSet = app
    .NewApiVersionSet()
    .HasApiVersion(new ApiVersion(1, 0))
    .ReportApiVersions()
    .Build();

RouteGroupBuilder api = app
    .MapGroup("/v{version:apiVersion}")
    .WithApiVersionSet(apiVersionSet)
    .RequireRateLimiting(RateLimitingConfiguration.DefaultPolicyName);

app.MapEndpoints(api);

app.MapHealthChecks("health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

await app.RunAsync();
