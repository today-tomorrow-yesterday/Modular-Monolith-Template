using Amazon.EventBridge;
using Amazon.SimpleSystemsManagement;
using Amazon.SQS;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Producer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quartz;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Infrastructure.EventBus.Aws;
using ModularTemplate.Infrastructure.EventBus.Emb;
using ModularTemplate.Infrastructure.EventBus.InMemory;
using ModularTemplate.Infrastructure.Resilience;
using System.Reflection;

namespace ModularTemplate.Infrastructure.EventBus;

public static class Startup
{
    /// <summary>
    /// Adds messaging services configured for the current environment.
    /// Development: in-memory event bus (synchronous, no external dependencies).
    /// Production: EventBridge producer + IEventReceiverFactory consumer (SQS via EventBridge).
    /// </summary>
    internal static IServiceCollection AddMessagingServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddScoped<IEventDispatcher, EventDispatcher>();

        if (environment.IsDevelopment())
        {
            services.AddScoped<IEventBus, InMemoryEventBus>();
        }
        else
        {
            // --- SQS Consumer (direct queue polling — Option B) ---
            services.AddOptions<SqsConsumerOptions>()
                .Bind(configuration.GetSection(SqsConsumerOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            // --- EventBridge Producer ---
            services.AddOptions<EmbProducerOptions>()
                .Bind(configuration.GetSection(EmbProducerOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddSingleton(new EventBridgeProducerConfigurationOptions());

            var embSettings = configuration.GetSection(EmbProducerOptions.SectionName).Get<EmbProducerOptions>()!;
            services.AddEmbProducer(embSettings.CostCenter, embSettings.EventBus);

            services.AddAWSService<IAmazonEventBridge>();
            services.AddAWSService<IAmazonSQS>();
            services.AddSingleton<IAmazonSimpleSystemsManagement>(new AmazonSimpleSystemsManagementClient());

            services.AddScoped<EmbEventBus>();
            services.AddScoped<IEventBus>(sp =>
            {
                var innerEventBus = sp.GetRequiredService<EmbEventBus>();
                var resilienceOptions = sp.GetRequiredService<IOptions<ResilienceOptions>>();
                var logger = sp.GetRequiredService<ILogger<ResilientEventBusWrapper>>();
                return new ResilientEventBusWrapper(innerEventBus, resilienceOptions, logger);
            });

        }

        return services;
    }

    /// <summary>
    /// Adds a Quartz-based SQS polling job for direct queue consumption (Option B).
    /// Only active in non-development environments.
    /// </summary>
    public static IServiceCollection AddSqsPolling<TJob>(
        this IServiceCollection services,
        IHostEnvironment environment,
        int pollingIntervalSeconds = 5)
        where TJob : class, IJob
    {
        if (!environment.IsDevelopment())
        {
            services.AddQuartz(q =>
            {
                var jobKey = new JobKey(typeof(TJob).Name);
                q.AddJob<TJob>(opts => opts.WithIdentity(jobKey).StoreDurably());
                q.AddTrigger(opts => opts
                    .ForJob(jobKey)
                    .WithIdentity($"{typeof(TJob).Name}-trigger")
                    .WithSimpleSchedule(x => x
                        .WithIntervalInSeconds(pollingIntervalSeconds)
                        .RepeatForever()));
            });
        }

        return services;
    }

    /// <summary>
    /// Adds an EventBridge consumer worker for a module (Option A). Only active in non-development environments.
    /// The worker binds to <see cref="EmbConsumerOptions"/> at <c>Messaging:EmbConsumer</c>.
    /// </summary>
    public static IServiceCollection AddEmbConsumerWorker<TWorker>(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
        where TWorker : EmbConsumerWorkerBase
    {
        if (!environment.IsDevelopment())
        {
            // IEventReceiverFactory registered here (not in AddMessagingServices) so that
            // modules using only Option B (SqsPollingJob) don't require AWS_ACCOUNT_ID/AWS_REGION.
            services.AddEventReceiverFactory();

            services.AddOptions<EmbConsumerOptions>()
                .Bind(configuration.GetSection(EmbConsumerOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddHostedService<TWorker>();
        }

        return services;
    }

    /// <summary>
    /// Registers integration event handlers from the specified assembly.
    /// </summary>
    public static IServiceCollection AddIntegrationEventHandlers(
        this IServiceCollection services,
        Assembly assembly)
    {
        var handlerTypes = assembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.IsInterface)
            .Where(t => t.GetInterfaces().Any(i =>
                i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>)));

        foreach (var handlerType in handlerTypes)
        {
            var interfaces = handlerType.GetInterfaces()
                .Where(i => i.IsGenericType &&
                            i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>));

            foreach (var @interface in interfaces)
            {
                services.AddScoped(@interface, handlerType);
            }
        }

        return services;
    }

    /// <summary>
    /// Registers domain event handlers from the specified assembly.
    /// Required because IDomainEventHandler&lt;T&gt; is not a MediatR type,
    /// so MediatR's RegisterServicesFromAssemblies does not discover them.
    /// </summary>
    public static IServiceCollection AddDomainEventHandlers(
        this IServiceCollection services,
        Assembly assembly)
    {
        var handlerTypes = assembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.IsInterface)
            .Where(t => t.GetInterfaces().Any(i =>
                i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)));

        foreach (var handlerType in handlerTypes)
        {
            services.AddScoped(handlerType);
        }

        return services;
    }
}
