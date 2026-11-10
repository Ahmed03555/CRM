using Crm.Application.Common.Behaviors;
using Crm.Application.Common.Notifications;
using Crm.Application.Features.Deals;
using Crm.Application.Features.Events;
using Crm.Application.Jobs;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers MediatR handlers + the pipeline (order matters):
    ///   Logging/Tracing → Validation → Cache invalidation → Handler
    /// plus the shared application services and background job classes.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssembly(assembly);
            config.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
            config.AddOpenBehavior(typeof(ValidationBehavior<,>));
            config.AddOpenBehavior(typeof(CacheInvalidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        // Shared services (one implementation of each rule → no duplicated logic).
        services.AddScoped<NotificationDispatcher>();
        services.AddScoped<WebhookDispatcher>();
        services.AddScoped<DealStageResolver>();

        // Background jobs are resolved from DI by the job server.
        services.AddScoped<ProcessAttachmentImageJob>();
        services.AddScoped<ContactCsvJobs>();
        services.AddScoped<DeliverWebhookJob>();
        services.AddScoped<RecalculateLeadScoresJob>();
        services.AddScoped<ActivityReminderJob>();
        services.AddScoped<TicketSlaMonitorJob>();
        services.AddScoped<RefreshTokenCleanupJob>();

        return services;
    }
}
