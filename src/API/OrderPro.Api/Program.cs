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
using OrderPro.Modules.Catalog.Bootstrapper;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Engagement.Bootstrapper;
using OrderPro.Modules.MarketingIntel.Infrastructure;
using OrderPro.Modules.Assistant.Infrastructure;
using OrderPro.Modules.SalesAi.Infrastructure;
using OrderPro.Modules.Notification.Bootstrapper;
using OrderPro.Modules.FieldSales.Bootstrapper;
using OrderPro.Modules.Finance.Bootstrapper;
using OrderPro.Modules.Identity.Bootstrapper;
using OrderPro.Modules.Inventory.Bootstrapper;
using OrderPro.Modules.Ordering.Bootstrapper;
using OrderPro.Modules.Pricing.Bootstrapper;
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
    CatalogModule.ApplicationAssembly,
    OrderPro.Modules.Ordering.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Pricing.Application.AssemblyReference.Assembly,
    InventoryModule.ApplicationAssembly,
    FinanceModule.ApplicationAssembly,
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
IConfiguration catalogConfiguration = builder.Configuration.ForModule("catalog");
IConfiguration customersConfiguration = builder.Configuration.ForCustomers(builder.Environment, args);

builder.Services.AddInfrastructure(
    DiagnosticsConfig.ServiceName,
    [
        OrderingModule.ConfigureConsumers(redisConnectionString, builder.Configuration.ForModule("ordering")),
        CustomersModule.ConfigureConsumers(customersConfiguration),
        CatalogModule.ConfigureConsumers(catalogConfiguration),
        PricingModule.ConfigureConsumers(builder.Configuration.ForModule("pricing")),
        InventoryModule.ConfigureConsumers(builder.Configuration.ForModule("inventory")),
        FinanceModule.ConfigureConsumers(builder.Configuration.ForModule("finance")),
        NotificationModule.ConfigureConsumers(builder.Configuration.ForModule("notification")),
        IdentityModule.ConfigureConsumers(builder.Configuration.ForModule("identity"))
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
builder.Services.AddCatalogModule(catalogConfiguration);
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

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Local"))
{
    app.ApplyMigrations();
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
