using FluentValidation;

namespace Modules.SampleShipments.Application.Shipments.CancelShipment;

internal sealed class CancelShipmentCommandValidator : AbstractValidator<CancelShipmentCommand>
{
    public CancelShipmentCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();
    }
}
