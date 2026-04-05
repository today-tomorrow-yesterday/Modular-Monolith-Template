using ModularTemplate.Application.Messaging;

namespace Modules.SampleSales.Application.Products.GetProduct;

public sealed record GetProductQuery(Guid ProductId) : IQuery<ProductResponse>;
