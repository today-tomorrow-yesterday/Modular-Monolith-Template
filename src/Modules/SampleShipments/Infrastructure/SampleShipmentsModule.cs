using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Domain.OrderCache;
using Modules.SampleShipments.Domain.Shipments;
using Modules.SampleShipments.Infrastructure.EventBus;
using ModularTemplate.Infrastructure.EventBus.Emb;
using Modules.SampleShipments.Infrastructure.Inbox;
using Modules.SampleShipments.Infrastructure.Outbox;
using Modules.SampleShipments.Infrastructure.Persistence;
using Modules.SampleShipments.Infrastructure.Persistence.Repositories;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Infrastructure;
using ModularTemplate.Infrastructure.EventBus;
using ModularTemplate.Infrastructure.Inbox.Job;
using ModularTemplate.Infrastructure.Outbox.Job;
using ModularTemplate.Infrastructure.Persistence;
using ProcessInboxJob = Modules.SampleShipments.Infrastructure.Inbox.ProcessInboxJob;
using ProcessOutboxJob = Modules.SampleShipments.Infrastructure.Outbox.ProcessOutboxJob;

namespace Modules.SampleShipments.Infrastructure;

public static class SampleShipmentsModule
{
    public static IServiceCollection AddSampleShipmentsModule(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string databaseConnectionString)
    {
        services
            .AddModuleDataSource<ISampleShipmentsModule>(databaseConnectionString)
            .AddPersistence(databaseConnectionString)
            .AddMessaging(configuration, environment);

        return services;
    }

    private static IServiceCollection AddPersistence(
        this IServiceCollection services,
        string databaseConnectionString)
    {
        services.AddModuleDbContext<ShipmentsDbContext>(databaseConnectionString, Schemas.Shipments);

        services.AddScoped<IShipmentRepository, ShipmentRepository>();
        services.AddScoped<IOrderCacheRepository, OrderCacheRepository>();
        services.AddScoped<IOrderCacheWriter, OrderCacheRepository>();
        services.AddScoped<IUnitOfWork<ISampleShipmentsModule>>(
            sp => sp.GetRequiredService<ShipmentsDbContext>());

        return services;
    }

    private static IServiceCollection AddMessaging(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddIntegrationEventHandlers(Presentation.AssemblyReference.Assembly);
        services.AddDomainEventHandlers(Application.AssemblyReference.Assembly);

        // Option A — EventBridge consumer (EventBridge → SQS via IEventReceiverFactory)
        services.AddEmbConsumerWorker<SampleShipmentsEmbConsumerWorker>(configuration, environment);

        // Option B — Direct SQS polling (Quartz-based)
        // services.AddSqsPolling<ProcessSqsJob>(environment);

        services.AddOptions<OutboxOptions>()
            .Bind(configuration.GetSection("Messaging:Outbox"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.ConfigureOptions<ConfigureProcessOutboxJob<ProcessOutboxJob>>();

        services.AddOptions<InboxOptions>()
            .Bind(configuration.GetSection("Messaging:Inbox"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.ConfigureOptions<ConfigureProcessInboxJob<ProcessInboxJob>>();

        return services;
    }
}
