using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Infrastructure.Persistence;
using ModularTemplate.Application.FeatureManagement;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain;
using ModularTemplate.Infrastructure.Outbox.Job;
using Quartz;

namespace Modules.SampleShipments.Infrastructure.Outbox;

[DisallowConcurrentExecution]
internal sealed class ProcessOutboxJob(
    IDbConnectionFactory<ISampleShipmentsModule> dbConnectionFactory,
    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    IOptions<OutboxOptions> outboxOptions,
    IFeatureFlagService featureFlagService,
    ILogger<ProcessOutboxJob> logger)
    : ProcessOutboxJobBase<ISampleShipmentsModule>(
        dbConnectionFactory, serviceScopeFactory, dateTimeProvider,
        outboxOptions, featureFlagService, logger)
{
    protected override string ModuleName => "SampleShipments";
    protected override string Schema => Schemas.Shipments;
    protected override Assembly HandlersAssembly => Application.AssemblyReference.Assembly;
}
