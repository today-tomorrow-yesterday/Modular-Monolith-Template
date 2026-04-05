namespace Modules.SampleOrders.Application.Customers.GetCustomer;

public sealed record CustomerResponse(
    Guid Id,
    string FirstName,
    string? MiddleName,
    string LastName,
    string FullName,
    string? Email,
    string Status,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    DateTime? ModifiedAtUtc,
    Guid? ModifiedByUserId);
