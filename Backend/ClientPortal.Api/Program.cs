using Microsoft.AspNetCore.DataProtection;
using ClientPortal.Api.Configuration;
using ClientPortal.Api.Data;
using ClientPortal.Api.Health;
using ClientPortal.Api.Middleware;
using ClientPortal.Api.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Formatting.Compact;

DotEnv.LoadIfPresent(Path.Combine(Directory.GetCurrentDirectory(), ".env"));

// Startup logger (fatal errors before the host is built). The host gets its own logger below.
Log.Logger = new LoggerConfiguration().WriteTo.Console(new RenderedCompactJsonFormatter()).CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

    builder.Host.UseSerilog((ctx, services, cfg) => cfg
        .ReadFrom.Configuration(ctx.Configuration)
        .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
        .Enrich.FromLogContext()
        .WriteTo.Console(new RenderedCompactJsonFormatter()), preserveStaticLogger: true);

    // ---- Database ----
    var dbOptions = DatabaseOptions.FromConfiguration(builder.Configuration);
    builder.Services.AddDbContext<ApplicationDbContext>(o => o
        .UseMySQL(dbOptions.BuildConnectionString())
        .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

    // ---- Application services ----
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddScoped<IClientService, ClientService>();
    builder.Services.AddSingleton(OtpOptions.FromConfiguration(builder.Configuration));
    builder.Services.AddScoped<IOtpService, OtpService>();
    builder.Services.AddScoped<IAuthService, AuthService>();
    builder.Services.AddMemoryCache();
    builder.Services.AddSingleton<OtpThrottle>();
    builder.Services.AddSingleton<AccountSelectionProtector>();
    builder.Services.AddSingleton<EmailQueue>();
    builder.Services.AddHostedService<EmailDispatcher>();
    builder.Services.AddHostedService<OtpCleanupService>();

    // Keys sign account-selection tokens (and auth cookies from M5). Persist them so restarts don't log everyone out.
    var dataProtection = builder.Services.AddDataProtection().SetApplicationName("DentilligentClientPortal");
    var keysDir = builder.Configuration["DATA_PROTECTION_KEYS_DIR"];
    if (!string.IsNullOrWhiteSpace(keysDir))
        dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysDir));

    // ---- Email ----
    var emailOptions = EmailOptions.FromConfiguration(builder.Configuration, builder.Environment);
    builder.Services.AddSingleton(emailOptions);
    switch (emailOptions.Provider)
    {
        case EmailProvider.Brevo:
            builder.Services.AddHttpClient<IEmailSender, BrevoEmailSender>(c =>
            {
                c.BaseAddress = new Uri(emailOptions.BrevoBaseUrl);
                c.Timeout = TimeSpan.FromSeconds(15);
            });
            break;
        case EmailProvider.File:
            builder.Services.AddSingleton<IEmailSender, FileEmailSender>();
            break;
        case EmailProvider.Memory:
            builder.Services.AddSingleton<IEmailSender, InMemoryEmailSender>();
            break;
    }

    // ---- Web ----
    builder.Services.AddControllers();
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
    builder.Services.AddPortalRateLimiting(builder.Configuration);
    builder.Services.AddPortalAuth(JwtOptions.FromConfiguration(builder.Configuration, builder.Environment));

    var corsOrigins = (builder.Configuration["CORS_ALLOWED_ORIGINS"] ?? "")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    {
        if (corsOrigins.Length > 0)
            p.WithOrigins(corsOrigins).AllowAnyHeader().WithMethods("GET", "POST", "PUT").AllowCredentials();
    }));

    // Behind Nginx on the Hostinger VPS.
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
        o.KnownProxies.Add(System.Net.IPAddress.Loopback);
    });

    var app = builder.Build();

    app.UseForwardedHeaders();
    app.UseExceptionHandler();
    app.UseMiddleware<SecurityHeadersMiddleware>();
    if (!app.Environment.IsDevelopment()) app.UseHsts();
    app.UseSerilogRequestLogging();
    app.UseRouting();
    app.UseCors();
    app.UseAuthentication();
    app.UseMiddleware<CsrfValidationMiddleware>();
    app.UseAuthorization();
    app.UseRateLimiter();

    app.MapControllers();
    app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
    app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Client portal API failed to start");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program;
