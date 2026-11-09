using Asp.Versioning;
using Asp.Versioning.Builder;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using OrderPro.Api.Extensions;
using OrderPro.Api.Middleware;
using OrderPro.Api.Configurations;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Infrastructure;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure;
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
using RabbitMQ.Client;
using Serilog;
using OrderPro.Api.OpenTelemetry;
using OrderPro.BuildingBlocks.Infrastructure.EventBus;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, loggerConfig) => loggerConfig.ReadFrom.Configuration(context.Configuration));

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddProblemDetails();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.CustomSchemaIds(t => t.FullName?.Replace("+", "."));
});

builder.Services.AddApplication([
    OrderPro.Modules.Identity.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Customers.Application.AssemblyReference.Assembly,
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
    OrderPro.Modules.SalesAi.Application.AssemblyReference.Assembly
]);

string databaseConnectionString = builder.Configuration.GetConnectionString("ReadDatabase")!;
string redisConnectionString = builder.Configuration.GetConnectionString("Cache")!;
string rabbitMqConnectionString = builder.Configuration.GetConnectionString("Queue")!;
var rabbitMqSettings = new RabbitMqSettings(rabbitMqConnectionString);

builder.Services.AddInfrastructure(
    DiagnosticsConfig.ServiceName,
    [
        OrderingModule.ConfigureConsumers(redisConnectionString),
        CustomersModule.ConfigureConsumers,
        CatalogModule.ConfigureConsumers,
        InventoryModule.ConfigureConsumers,
        FinanceModule.ConfigureConsumers,
        NotificationModule.ConfigureConsumers
    ],
    rabbitMqSettings,
    databaseConnectionString,
    redisConnectionString,
    builder.Configuration);

builder.Configuration.AddModuleConfiguration(["customers", "identity", "catalog", "ordering", "pricing", "inventory", "finance", "fieldsales", "engagement", "notification", "marketingintel", "assistant", "salesai"], builder.Environment);

Uri keyCloakHealthUri = builder.Configuration.GetKeyCloakHealthUrl();
Uri rabbitMqHealthUri = CreateRabbitMqHealthUri(rabbitMqSettings);
builder.Services.AddHealthChecks()
    .AddSqlServer(databaseConnectionString)
    .AddRedis(redisConnectionString)
    .AddRabbitMQ(async _ =>
    {
        var factory = new ConnectionFactory { Uri = rabbitMqHealthUri };
        return await factory.CreateConnectionAsync();
    })
    .AddUrlGroup(keyCloakHealthUri);

builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddCustomersModule(builder.Configuration);
builder.Services.AddCatalogModule(builder.Configuration);
builder.Services.AddOrderingModule(builder.Configuration);
builder.Services.AddPricingModule(builder.Configuration);
builder.Services.AddInventoryModule(builder.Configuration);
builder.Services.AddFinanceModule(builder.Configuration);
builder.Services.AddFieldSalesModule(builder.Configuration);
builder.Services.AddEngagementModule(builder.Configuration);
builder.Services.AddNotificationModule(builder.Configuration);
builder.Services.AddMarketingIntelModule(builder.Configuration);
builder.Services.AddAssistantModule(builder.Configuration);
builder.Services.AddSalesAiModule(builder.Configuration);

builder.Services.AddCorsConfiguration(builder.Configuration);

builder.Services.ConfigureOptions<ConfigureSwaggerOptions>();

WebApplication app = builder.Build();
if (app.Environment.IsDevelopment()  || app.Environment.IsEnvironment("Local") || app.Environment.IsEnvironment("Stage"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
    if(!app.Environment.IsEnvironment("Stage")){app.ApplyMigrations();}
}

app.UseSerilogRequestLogging();

app.UseExceptionHandler();

app.UseCors("Default");

app.UseAuthentication();

app.UseMiddleware<VisitorStoreSessionMiddleware>();

app.UseAuthorization();

ApiVersionSet apiVersionSet = app
    .NewApiVersionSet()
    .HasApiVersion(new ApiVersion(1, 0))
    .ReportApiVersions()
    .Build();

RouteGroupBuilder api = app
    .MapGroup("/v{version:apiVersion}")
    .WithApiVersionSet(apiVersionSet);

app.MapEndpoints(api);

app.MapHealthChecks("health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

await app.RunAsync();

static Uri CreateRabbitMqHealthUri(RabbitMqSettings settings)
{
    var uri = new Uri(settings.Host);
    var builder = new UriBuilder(uri)
    {
        UserName = settings.Username,
        Password = settings.Password
    };

    return builder.Uri;
}