using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TravelApp.Application.Common.Behaviors;
using TravelApp.Application.Common.Storage;
using TravelApp.Application.Features.Campaigns;
using TravelApp.Application.Features.Media;
using TravelApp.Application.Features.Posts;
using TravelApp.Application.Features.Publications;

namespace TravelApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<GenerationTrigger>();
        services.AddScoped<AiFootage>();
        services.AddScoped<Features.AiModels.AiModelProbeResolver>();
        services.AddScoped<StorageQuota>(); // StorageOptions are bound by the Infrastructure layer
        services.AddScoped<PostReader>();
        services.AddScoped<PublicationDispatcher>();
        services.AddScoped<Features.WhatsApp.WhatsAppLinks>();
        services.AddScoped<Features.WhatsApp.WhatsAppSending>();
        services.AddScoped<Features.WhatsApp.Assistant.AssistantRunner>();
        services.AddScoped<Features.WhatsApp.IWhatsAppEventObserver, Features.WhatsApp.TemplateStatusObserver>();
        services.AddScoped<MediaAssetReader>();
        services.AddScoped<MediaProcessingDispatcher>();
        services.AddScoped<Features.Samples.SampleReader>();
        services.AddScoped<Features.Samples.SampleAnalysisDispatcher>();
        services.AddScoped<Features.Insights.InsightsSyncer>();
        services.AddScoped<Features.Ads.AdReader>();
        services.AddScoped<Features.Ads.AdAccess>();

        return services;
    }
}
