using ModularTemplate.Application.EventBus;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Domain;
using ModularTemplate.Domain.Entities;
using ModularTemplate.Presentation.Endpoints;
using NetArchTest.Rules;
using System.Reflection;
using Xunit;

namespace ModularTemplate.ArchitectureTests;

/// <summary>
/// Convention enforcement tests that catch common developer mistakes.
/// These go beyond layer dependency checks — they enforce structural patterns
/// that keep the architecture clean as modules grow.
/// </summary>
public sealed class ConventionTests : BaseTest
{
    #region 1. No Commands/Queries in Infrastructure

    /// <summary>
    /// Infrastructure must never define ICommand or IQuery types.
    /// A developer might be tempted to dispatch commands from Infrastructure
    /// because it has access to the Application layer — this is wrong.
    /// Infrastructure should only implement interfaces defined in Application.
    /// </summary>
    [Fact]
    public void Infrastructure_ShouldNotDefine_CommandsOrQueries()
    {
        var infrastructures = GetModuleAssemblies("Infrastructure");
        var violations = new List<string>();

        foreach (var (moduleName, assembly) in infrastructures)
        {
            var commandTypes = assembly.GetTypes()
                .Where(t => t.GetInterfaces().Any(i =>
                    i == typeof(IBaseCommand) ||
                    (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQuery<>))))
                .ToList();

            foreach (var type in commandTypes)
            {
                violations.Add($"{moduleName}.Infrastructure.{type.Name} implements ICommand or IQuery — commands/queries belong in Application");
            }
        }

        if (CommonInfrastructureAssembly is not null)
        {
            var commonCommandTypes = CommonInfrastructureAssembly.GetTypes()
                .Where(t => t.GetInterfaces().Any(i =>
                    i == typeof(IBaseCommand) ||
                    (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQuery<>))))
                .ToList();

            foreach (var type in commonCommandTypes)
            {
                violations.Add($"Common.Infrastructure.{type.Name} implements ICommand or IQuery — commands/queries belong in Application");
            }
        }

        Assert.True(violations.Count == 0,
            $"Infrastructure must not define commands or queries:\n{string.Join("\n", violations)}");
    }

    #endregion

    #region 2. No Commands/Queries Defined in Presentation

    /// <summary>
    /// Presentation dispatches commands/queries via ISender — it must never define them.
    /// Commands and queries belong exclusively in the Application layer.
    /// </summary>
    [Fact]
    public void Presentation_ShouldNotDefine_CommandsOrQueries()
    {
        var presentations = GetModuleAssemblies("Presentation");
        var violations = new List<string>();

        foreach (var (moduleName, assembly) in presentations)
        {
            var commandTypes = assembly.GetTypes()
                .Where(t => t.GetInterfaces().Any(i =>
                    i == typeof(IBaseCommand) ||
                    (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQuery<>))))
                .ToList();

            foreach (var type in commandTypes)
            {
                violations.Add($"{moduleName}.Presentation.{type.Name} defines ICommand or IQuery — these belong in Application");
            }
        }

        Assert.True(violations.Count == 0,
            $"Presentation must not define commands or queries:\n{string.Join("\n", violations)}");
    }

    #endregion

    #region 3. Entities Must Inherit from Entity Base

    /// <summary>
    /// All classes in Domain that implement IAggregateRoot must inherit from Entity.
    /// Prevents developers from creating aggregate roots without the base class
    /// (missing Id, DomainEvents, Raise()).
    /// </summary>
    [Fact]
    public void AggregateRoots_MustInheritFrom_EntityBaseClass()
    {
        var domains = GetModuleAssemblies("Domain");
        var violations = new List<string>();

        foreach (var (moduleName, assembly) in domains)
        {
            var aggregateRoots = assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract)
                .Where(t => typeof(IAggregateRoot).IsAssignableFrom(t))
                .Where(t => !IsEntityDerived(t))
                .ToList();

            foreach (var type in aggregateRoots)
            {
                violations.Add($"{moduleName}.{type.Name} implements IAggregateRoot but does not inherit from Entity");
            }
        }

        Assert.True(violations.Count == 0,
            $"Aggregate roots must inherit from Entity (or SoftDeletableEntity/AuditableEntity):\n{string.Join("\n", violations)}");
    }

    #endregion

    #region 4. Handlers Must Be Sealed and Internal

    /// <summary>
    /// All command and query handlers must be sealed and internal.
    /// Sealed prevents uncontrolled subclassing. Internal keeps them as implementation details.
    /// </summary>
    [Fact]
    public void Handlers_MustBeSealed()
    {
        var applications = GetModuleAssemblies("Application");
        var violations = new List<string>();

        foreach (var (moduleName, assembly) in applications)
        {
            var unsealedHandlers = assembly.GetTypes()
                .Where(IsHandlerType)
                .Where(t => !t.IsSealed)
                .ToList();

            foreach (var type in unsealedHandlers)
            {
                violations.Add($"{moduleName}.Application.{type.Name} is a handler but is not sealed");
            }
        }

        Assert.True(violations.Count == 0,
            $"All handlers must be sealed:\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void Handlers_MustNotBePublic()
    {
        var applications = GetModuleAssemblies("Application");
        var violations = new List<string>();

        foreach (var (moduleName, assembly) in applications)
        {
            var publicHandlers = assembly.GetTypes()
                .Where(IsHandlerType)
                .Where(t => t.IsPublic)
                .ToList();

            foreach (var type in publicHandlers)
            {
                violations.Add($"{moduleName}.Application.{type.Name} is a handler but is public — should be internal");
            }
        }

        Assert.True(violations.Count == 0,
            $"All handlers must be internal (not public):\n{string.Join("\n", violations)}");
    }

    #endregion

    #region 5. Endpoints Must Implement IEndpoint

    /// <summary>
    /// All endpoint classes in Presentation must implement IEndpoint.
    /// Prevents loose endpoint classes that bypass the module registration system.
    /// </summary>
    [Fact]
    public void EndpointClasses_MustImplement_IEndpoint()
    {
        var presentations = GetModuleAssemblies("Presentation");
        var violations = new List<string>();

        foreach (var (moduleName, assembly) in presentations)
        {
            var endpointClasses = assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract)
                .Where(t => t.Name.EndsWith("Endpoint"))
                .Where(t => !typeof(IEndpoint).IsAssignableFrom(t))
                .ToList();

            foreach (var type in endpointClasses)
            {
                violations.Add($"{moduleName}.Presentation.{type.Name} is named *Endpoint but does not implement IEndpoint");
            }
        }

        Assert.True(violations.Count == 0,
            $"All endpoint classes must implement IEndpoint:\n{string.Join("\n", violations)}");
    }

    #endregion

    #region 6. Domain Must Not Use Infrastructure Types

    /// <summary>
    /// Domain must not reference infrastructure concerns like DbContext, HttpClient,
    /// or MediatR's ISender. These are dependency inversion violations.
    /// </summary>
    [Fact]
    public void Domain_ShouldNotDependOn_InfrastructureConcerns()
    {
        var domains = GetModuleAssemblies("Domain");
        var forbiddenNamespaces = new[]
        {
            "Microsoft.EntityFrameworkCore",
            "System.Net.Http",
            "MediatR",
            "Npgsql",
            "Dapper",
            "Quartz",
            "StackExchange.Redis"
        };

        foreach (var (moduleName, assembly) in domains)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenNamespaces)
                .GetResult();

            Assert.True(result.IsSuccessful,
                $"{moduleName}.Domain must not depend on infrastructure types ({string.Join(", ", forbiddenNamespaces)}). " +
                $"Found: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
        }

        if (CommonDomainAssembly is not null)
        {
            var result = Types.InAssembly(CommonDomainAssembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenNamespaces)
                .GetResult();

            Assert.True(result.IsSuccessful,
                $"Common.Domain must not depend on infrastructure types. " +
                $"Found: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
        }
    }

    #endregion

    #region 7. Integration Events Must Be Records

    /// <summary>
    /// All integration events must be records (immutable by design).
    /// Classes would allow mutation after publishing, breaking event-sourcing guarantees.
    /// </summary>
    [Fact]
    public void IntegrationEvents_MustBeRecords()
    {
        var integrationEventAssemblies = GetModuleAssemblies("IntegrationEvents");
        var violations = new List<string>();

        foreach (var (moduleName, assembly) in integrationEventAssemblies)
        {
            var eventTypes = assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract)
                .Where(t => typeof(IntegrationEvent).IsAssignableFrom(t))
                .Where(t => !IsRecord(t))
                .ToList();

            foreach (var type in eventTypes)
            {
                violations.Add($"{moduleName}.IntegrationEvents.{type.Name} is a class, not a record");
            }
        }

        Assert.True(violations.Count == 0,
            $"Integration events must be records (sealed record ... : IntegrationEvent):\n{string.Join("\n", violations)}");
    }

    #endregion

    #region 8. No MediatR Dispatch from Domain

    /// <summary>
    /// Domain must never reference MediatR's ISender or IMediator.
    /// Domain raises events via Raise() — the infrastructure dispatches them.
    /// </summary>
    [Fact]
    public void Domain_ShouldNotUse_MediatRDispatch()
    {
        var domains = GetModuleAssemblies("Domain");

        foreach (var (moduleName, assembly) in domains)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOn("MediatR")
                .GetResult();

            Assert.True(result.IsSuccessful,
                $"{moduleName}.Domain must not reference MediatR. Domain raises events via Raise(), not ISender. " +
                $"Found: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
        }
    }

    #endregion

    #region 9. Repositories Must Be in Infrastructure

    /// <summary>
    /// Repository implementations (classes implementing IRepository or IReadRepository)
    /// must only exist in Infrastructure — never in Application, Domain, or Presentation.
    /// </summary>
    [Fact]
    public void RepositoryImplementations_MustBeIn_Infrastructure()
    {
        var nonInfraLayers = new[] { "Domain", "Application", "Presentation" };
        var violations = new List<string>();

        foreach (var layer in nonInfraLayers)
        {
            var assemblies = GetModuleAssemblies(layer);

            foreach (var (moduleName, assembly) in assemblies)
            {
                var repoImplementations = assembly.GetTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && !t.IsInterface)
                    .Where(t => t.GetInterfaces().Any(i =>
                        i.IsGenericType && (
                            i.GetGenericTypeDefinition() == typeof(IRepository<,>) ||
                            i.GetGenericTypeDefinition() == typeof(IReadRepository<,>))))
                    .ToList();

                foreach (var type in repoImplementations)
                {
                    violations.Add($"{moduleName}.{layer}.{type.Name} implements IRepository but is not in Infrastructure");
                }
            }
        }

        Assert.True(violations.Count == 0,
            $"Repository implementations must only exist in Infrastructure:\n{string.Join("\n", violations)}");
    }

    #endregion

    #region 10. Aggregate Roots Must Be Sealed

    /// <summary>
    /// All concrete aggregate roots must be sealed.
    /// Prevents inheritance hierarchies that complicate aggregate boundaries.
    /// </summary>
    [Fact]
    public void AggregateRoots_MustBeSealed()
    {
        var domains = GetModuleAssemblies("Domain");
        var violations = new List<string>();

        foreach (var (moduleName, assembly) in domains)
        {
            var unsealedAggregates = assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract)
                .Where(t => typeof(IAggregateRoot).IsAssignableFrom(t))
                .Where(t => !t.IsSealed)
                .ToList();

            foreach (var type in unsealedAggregates)
            {
                violations.Add($"{moduleName}.{type.Name} is an aggregate root but is not sealed");
            }
        }

        Assert.True(violations.Count == 0,
            $"All aggregate roots must be sealed:\n{string.Join("\n", violations)}");
    }

    #endregion

    #region Helpers

    private static bool IsEntityDerived(Type type)
    {
        var baseType = type.BaseType;
        while (baseType is not null)
        {
            if (baseType == typeof(Entity))
            {
                return true;
            }
            baseType = baseType.BaseType;
        }
        return false;
    }

    private static bool IsHandlerType(Type type)
    {
        if (!type.IsClass || type.IsAbstract)
        {
            return false;
        }

        return type.GetInterfaces().Any(i =>
            i.IsGenericType && (
                i.GetGenericTypeDefinition() == typeof(ICommandHandler<>) ||
                i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) ||
                i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)));
    }

    private static bool IsRecord(Type type)
    {
        // Records have a compiler-generated EqualityContract property
        return type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance) is not null;
    }

    #endregion
}
