using ModularTemplate.Application.Messaging;

namespace Modules.SampleSales.Application.Catalogs.UpdateCatalog;

public sealed record UpdateCatalogCommand(
    Guid CatalogId,
    string Name,
    string? Description) : ICommand;
