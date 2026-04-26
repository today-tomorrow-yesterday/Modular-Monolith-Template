using FluentValidation;

namespace Modules.SampleShipments.Application.Shipments.CreateShipment;

internal sealed class CreateShipmentCommandValidator : AbstractValidator<CreateShipmentCommand>
{
    public CreateShipmentCommandValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty();

        RuleFor(x => x.Carrier)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ServiceLevel)
            .NotEmpty()
            .MaximumLength(50);

        RuleFor(x => x.ShipToName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.ShipToAddressLine1)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.ShipToAddressLine2)
            .MaximumLength(300);

        RuleFor(x => x.ShipToCity)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ShipToState)
            .NotEmpty()
            .Length(2);

        RuleFor(x => x.ShipToPostalCode)
            .NotEmpty()
            .MaximumLength(20);

        RuleFor(x => x.ShipToCountry)
            .NotEmpty()
            .Length(2);
    }
}
