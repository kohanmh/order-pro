using Asp.Versioning;
using Asp.Versioning.Builder;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using OrderPro.Api.Extensions;
using OrderPro.Api.Middleware;
using OrderPro.Api.Configurations;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Infrastructure;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.MarketingIntel.Infrastructure;
using OrderPro.Modules.Assistant.Infrastructure;
using OrderPro.Modules.SalesAi.Infrastructure;
using OrderPro.Modules.Notification.Infrastructure;
using OrderPro.Modules.FieldSales.Infrastructure;
using OrderPro.Modules.Finance.Infrastructure;
using OrderPro.Modules.Identity.Infrastructure;
using OrderPro.Modules.Inventory.Infrastructure;
using OrderPro.Modules.Ordering.Infrastructure;
using OrderPro.Modules.Pricing.Infrastructure;
using OrderPro.Modules.DataImport.Infrastructure;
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

builder.Services.AddApplication([
    OrderPro.Modules.Identity.Application.AssemblyReference.Assembly,
    CustomersModule.ApplicationAssembly,
    OrderPro.Modules.Catalog.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Ordering.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Pricing.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Inventory.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Finance.Application.AssemblyReference.Assembly,
    OrderPro.Modules.FieldSales.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Engagement.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Notification.Application.AssemblyReference.Assembly,
    OrderPro.Modules.MarketingIntel.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Assistant.Application.AssemblyReference.Assembly,
    OrderPro.Modules.SalesAi.Application.AssemblyReference.Assembly,
    OrderPro.Modules.DataImport.Application.AssemblyReference.Assembly
]);

string redisConnectionString = builder.Configuration.GetConnectionString("Cache")!;
string rabbitMqConnectionString = builder.Configuration.GetConnectionString("Queue")!;
var rabbitMqSettings = new RabbitMqSettings(rabbitMqConnectionString);

builder.Configuration.AddModuleConfiguration(["customers", "identity", "catalog", "ordering", "pricing", "inventory", "finance", "fieldsales", "engagement", "notification", "marketingintel", "assistant", "salesai", "dataImport"], builder.Environment);

if (builder.Environment.IsDevelopment() ||
    builder.Environment.IsEnvironment("Local") ||
    builder.Environment.IsEnvironment("Local-stage"))
{
    builder.Configuration.AddEnvironmentVariables();
    builder.Configuration.AddCommandLine(args);
}

string databaseConnectionString = DbConnectionFactory.GetRequiredConnectionString(builder.Configuration, "ReadDatabase");
_ = DbConnectionFactory.GetRequiredConnectionString(builder.Configuration, "WriteDatabase");
IConfiguration customersConfiguration = builder.Configuration.ForCustomers(builder.Environment, args);

builder.Services.AddInfrastructure(
    DiagnosticsConfig.ServiceName,
    [
        OrderingModule.ConfigureConsumers(redisConnectionString),
        CustomersModule.ConfigureConsumers(customersConfiguration),
        CatalogModule.ConfigureConsumers,
        InventoryModule.ConfigureConsumers,
        FinanceModule.ConfigureConsumers,
        NotificationModule.ConfigureConsumers
    ],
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

builder.Services.AddIdentityModule(builder.Configuration.ForModule("identity"));
builder.Services.AddCustomersModule(customersConfiguration);
builder.Services.AddCatalogModule(builder.Configuration.ForModule("catalog"));
builder.Services.AddOrderingModule(builder.Configuration.ForModule("ordering"));
builder.Services.AddPricingModule(builder.Configuration.ForModule("pricing"));
builder.Services.AddInventoryModule(builder.Configuration.ForModule("inventory"));
builder.Services.AddFinanceModule(builder.Configuration.ForModule("finance"));
builder.Services.AddFieldSalesModule(builder.Configuration.ForModule("fieldsales"));
builder.Services.AddEngagementModule(builder.Configuration.ForModule("engagement"));
builder.Services.AddNotificationModule(builder.Configuration.ForModule("notification"));
builder.Services.AddMarketingIntelModule(builder.Configuration.ForModule("marketingintel"));
builder.Services.AddAssistantModule(builder.Configuration.ForModule("assistant"));
builder.Services.AddSalesAiModule(builder.Configuration.ForModule("salesai"));
builder.Services.AddDataImportModule(builder.Configuration.ForModule("dataImport"));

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

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Local-stage"))
{
    app.ApplyMigrations();
}

if (app.Environment.IsEnvironment("Local"))
{
    await app.ApplyCustomersMigrationsAsync(app.Lifetime.ApplicationStopping);
}
else
{
    await app.VerifyCustomersSchemaAsync(app.Lifetime.ApplicationStopping);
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
