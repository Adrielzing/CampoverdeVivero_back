using System.Text.Json.Serialization;
using Campoverde.Api;
using Campoverde.Api.Extensions;
using Campoverde.Api.Filters;
using Campoverde.Api.Middlewares;
using Campoverde.Application;
using Campoverde.Application.Common.Tracing;
using Campoverde.Infrastructure;
using Campoverde.Infrastructure.Services;
using Microsoft.Extensions.FileProviders;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    const string corsPolicyName = "FrontendCorsPolicy";
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (allowedOrigins.Length == 0 && !builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Cors:AllowedOrigins must list the frontend origins outside Development.");
    }

    builder.Services.AddCors(options => options.AddPolicy(corsPolicyName, policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()
        .WithExposedHeaders(RequestTrace.HeaderName, IdempotentAttribute.ReplayedHeader)));

    builder.Services.AddControllers(options =>
        {
            options.Filters.Add<PasswordChangeRequiredFilter>();
            options.Filters.Add<AuditFlushFilter>();
        })
        .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
        .ConfigureApiBehaviorOptions(options =>
            options.InvalidModelStateResponseFactory = InvalidRequestResponse.Create);
    builder.Services.AddApiServices(builder.Configuration);
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    builder.Services.AddTrustedProxies(builder.Configuration);

    var app = builder.Build();

    // Primero: la IP real del cliente la usan los logs, el límite de intentos y la bitácora.
    app.UseForwardedHeaders();

    app.UseMiddleware<TraceIdMiddleware>();
    app.UseMiddleware<SecurityHeadersMiddleware>();

    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();
    }

    app.UseSerilogRequestLogging(options =>
        options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
            diagnostics.Set("ClientIp", httpContext.Connection.RemoteIpAddress?.ToString()));
    app.UseExceptionHandler();
    app.UseCors(corsPolicyName);

    // Fotos de productos: públicas, con nombres generados por el servidor.
    var storage = app.Services.GetRequiredService<LocalFileStorage>();
    Directory.CreateDirectory(storage.RootPath);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(storage.RootPath),
        RequestPath = "/files",
    });
    app.UseAuthentication();
    app.UseMiddleware<UserLogContextMiddleware>();
    app.UseRateLimiter();
    app.UseAuthorization();
    app.UseScalarDocumentation();
    app.MapControllers();

    app.MapGet("/api/health", () => Results.Ok(new { status = "Healthy", timestamp = DateTimeOffset.UtcNow }))
       .WithName("HealthCheck")
       .WithTags("System Health");

    await app.InitialiseDatabaseAsync();
    await app.BootstrapAdminAsync();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program;
