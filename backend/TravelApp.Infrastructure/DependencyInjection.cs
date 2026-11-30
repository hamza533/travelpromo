using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Infrastructure.Email;
using TravelApp.Infrastructure.Identity;
using TravelApp.Infrastructure.Meta;
using TravelApp.Infrastructure.Media;
using TravelApp.Infrastructure.Persistence;
using TravelApp.Infrastructure.Publishing;
using TravelApp.Infrastructure.Security;
using TravelApp.Infrastructure.Workflows;

namespace TravelApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        AddPersistence(services, configuration);
        AddIdentityAndJwt(services);
        AddDataProtection(services, configuration);
        AddWorkflows(services);
        AddMedia(services);
        AddEmailAndLinks(services);
        AddMeta(services);
        return services;
    }

    private static void AddEmailAndLinks(IServiceCollection services)
    {
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.SectionName);
        services.AddOptions<AppLinksOptions>().BindConfiguration(AppLinksOptions.SectionName);
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
    }

    private static void AddMeta(IServiceCollection services)
    {
        services.AddOptions<MetaOptions>().BindConfiguration(MetaOptions.SectionName);
        services.AddHttpClient<IMetaGraphClient, MetaGraphClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<IOAuthStateProtector, OAuthStateProtector>();

        // WhatsApp Business Platform: sending, connecting numbers and checking Meta's callback signatures.
        services.AddOptions<TravelApp.Application.Common.WhatsApp.WhatsAppOptions>().BindConfiguration(TravelApp.Application.Common.WhatsApp.WhatsAppOptions.SectionName);
        services.AddOptions<TravelApp.Application.Features.AccessKeys.ConnectedToolsOptions>().BindConfiguration(TravelApp.Application.Features.AccessKeys.ConnectedToolsOptions.SectionName);
        services.AddHttpClient<IWhatsAppClient, WhatsApp.WhatsAppCloudClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<Security.MetaWebhookSignature>();

        // The agency's own AI model (bring your own key). Timeouts are per call; connections to
        // private addresses are refused unless explicitly allowed for local development.
        services.AddOptions<Ai.AiOptions>().BindConfiguration(Ai.AiOptions.SectionName);
        services.AddHttpClient(Ai.AiModelClient.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(sp => Ai.AiEndpointGuard.Handler(
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Ai.AiOptions>>().Value.AllowPrivateEndpoints));
        services.AddScoped<IAiModelClient, Ai.AiModelClient>();
        services.AddOptions<Ai.BuiltInAiOptions>().BindConfiguration(Ai.BuiltInAiOptions.SectionName);
        services.AddScoped<IAiTargetResolver, Ai.AiTargetResolver>();
    }

    private static void AddMedia(IServiceCollection services)
    {
        services.AddOptions<MediaOptions>()
            .BindConfiguration(MediaOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<StorageOptions>().BindConfiguration(StorageOptions.SectionName);
        services.AddSingleton<IMediaStorage, LocalDiskMediaStorage>();
        services.AddOptions<Background.BackgroundOptions>().BindConfiguration(Background.BackgroundOptions.SectionName);
        services.AddHostedService<PublicationScheduler>();
        services.AddHostedService<InsightsSyncService>();
        services.AddHostedService<WhatsApp.WhatsAppAssistantWorker>();
    }

    private static void AddPersistence(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");

        services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>("database");
    }

    private static void AddIdentityAndJwt(IServiceCollection services)
    {
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager();

        services.AddOptions<TravelApp.Application.Features.Auth.SignUpOptions>().BindConfiguration(TravelApp.Application.Features.Auth.SignUpOptions.SectionName);
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The app signs in with JWTs; connected tools (Claude, Cursor, Codex…) with personal access
        // keys ("Bearer tp_…"). A selector scheme routes each request to the right check.
        services.AddAuthentication(Security.AccessKeyAuthentication.SelectorScheme)
            .AddPolicyScheme(Security.AccessKeyAuthentication.SelectorScheme, "App or connected tool", o =>
                o.ForwardDefaultSelector = context => Security.AccessKeyAuthentication.KeyFrom(context.Request) is not null
                    ? Security.AccessKeyAuthentication.Scheme
                    : Security.UploadPass.From(context.Request) is not null
                        ? Security.UploadPass.Scheme
                        : JwtBearerDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, Security.AccessKeyHandler>(Security.AccessKeyAuthentication.Scheme, null)
            .AddJwtBearer()
            // Direct uploads from the browser (see UploadPass): the pass comes in its own header.
            .AddJwtBearer(Security.UploadPass.Scheme, o => o.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    context.Token = Security.UploadPass.From(context.Request);
                    return Task.CompletedTask;
                },
            });
        services.AddOptions<Security.UploadOptions>().BindConfiguration(Security.UploadOptions.SectionName);
        services.AddSingleton<Security.UploadPassIssuer>();
        services.AddOptions<JwtBearerOptions>(Security.UploadPass.Scheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = Security.UploadPass.AudienceFor(jwt),
                    IssuerSigningKey = jwt.GetSecurityKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                // Keep claim names as issued ("sub", "agency_id") instead of mapping to WS-* URIs.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.GetSecurityKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
    }

    private static void AddDataProtection(IServiceCollection services, IConfiguration configuration)
    {
        var builder = services.AddDataProtection()
            .SetApplicationName(configuration["DataProtection:ApplicationName"] ?? "TravelApp")
            .UseCryptographicAlgorithms(new AuthenticatedEncryptorConfiguration
            {
                EncryptionAlgorithm = EncryptionAlgorithm.AES_256_CBC,
                ValidationAlgorithm = ValidationAlgorithm.HMACSHA256,
            });

        // Keys must outlive containers, or every stored Meta token becomes undecryptable.
        if (configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
            builder.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

        services.AddSingleton<ITokenProtector, TokenProtector>();
    }

    private static void AddWorkflows(IServiceCollection services)
    {
        services.AddOptions<N8nOptions>()
            .BindConfiguration(N8nOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<WebhookSignature>();

        // No retry policy on purpose: n8n webhook triggers aren't idempotent, so a retried POST
        // could start a second render. Failures surface as a Failed campaign the user can retry.
        services.AddHttpClient<IWorkflowDispatcher, N8nWorkflowDispatcher>((sp, client) =>
        {
            var n8n = sp.GetRequiredService<IOptions<N8nOptions>>().Value;
            client.BaseAddress = n8n.BaseUrl;
            // Each call applies its own deadline (short dispatches, long synchronous AI drafts).
            client.Timeout = Timeout.InfiniteTimeSpan;
        });
    }
}
