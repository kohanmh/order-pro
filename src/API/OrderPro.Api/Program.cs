using Asp.Versioning;
using Asp.Versioning.Builder;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using OrderPro.Api.Extensions;
using OrderPro.Api.Middleware;
using OrderPro.Api.OpenApi;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Infrastructure;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Identity.Infrastructure;
using Serilog;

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
    OrderPro.Modules.Customers.Application.AssemblyReference.Assembly,
    OrderPro.Modules.Identity.Application.AssemblyReference.Assembly
]);

string databaseConnectionString = builder.Configuration.GetConnectionString("Database")!;
string redisConnectionString = builder.Configuration.GetConnectionString("Cache")!;

builder.Services.AddInfrastructure(databaseConnectionString, redisConnectionString);

builder.Configuration.AddModuleConfiguration(["customers", "identity"]);

builder.Services.AddHealthChecks()
    .AddSqlServer(databaseConnectionString)
    .AddRedis(redisConnectionString)
    .AddUrlGroup(new Uri(builder.Configuration.GetValue<string>("KeyCloak:HealthUrl")!), HttpMethod.Get, "keycloak");

builder.Services.AddCustomersModule(builder.Configuration);
builder.Services.AddIdentityModule(builder.Configuration);

string[] allowedOrigins = ["http://localhost:5173", "http://localhost:3000", "http://localhost:5000"];

CorsPolicyBuilder corsBuilder = new CorsPolicyBuilder()
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials();

builder.Services.AddCors(options => { options.AddPolicy("SiteCorsPolicy", corsBuilder.Build()); });
builder.Services.ConfigureOptions<ConfigureSwaggerOptions>();

WebApplication app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.ApplyMigrations();
}

app.UseSerilogRequestLogging();

app.UseExceptionHandler();

app.UseCors("SiteCorsPolicy");

app.UseAuthentication();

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
