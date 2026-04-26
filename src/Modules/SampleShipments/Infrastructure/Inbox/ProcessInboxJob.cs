using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Infrastructure.Persistence;
using ModularTemplate.Application.FeatureManagement;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain;
using ModularTemplate.Infrastructure.Inbox.Job;
using Quartz;

namespace Modules.SampleShipments.Infrastructure.Inbox;

[DisallowConcurrentExecution]
internal sealed class ProcessInboxJob(
    IDbConnectionFactory<ISampleShipmentsModule> dbConnectionFactory,
    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    IOptions<InboxOptions> inboxOptions,
    IFeatureFlagService featureFlagService,
    ILogger<ProcessInboxJob> logger)
    : ProcessInboxJobBase<ISampleShipmentsModule>(
        dbConnectionFactory, serviceScopeFactory, dateTimeProvider,
        inboxOptions, featureFlagService, logger)
{
    protected override string ModuleName => "SampleShipments";
    protected override string Schema => Schemas.Shipments;
    protected override Assembly HandlersAssembly => Presentation.AssemblyReference.Assembly;
}
