using FluentValidation;

namespace Modules.SampleShipments.Application.Shipments.AddPackageToShipment;

internal sealed class AddPackageToShipmentCommandValidator : AbstractValidator<AddPackageToShipmentCommand>
{
    public AddPackageToShipmentCommandValidator()
    {
        RuleFor(x => x.ShipmentId)
            .NotEmpty();

        RuleFor(x => x.TrackingNumber)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.WeightLbs)
            .GreaterThan(0);

        RuleFor(x => x.LengthIn)
            .GreaterThan(0);

        RuleFor(x => x.WidthIn)
            .GreaterThan(0);

        RuleFor(x => x.HeightIn)
            .GreaterThan(0);

        RuleFor(x => x.DeclaredValueUsd)
            .GreaterThanOrEqualTo(0)
            .When(x => x.DeclaredValueUsd.HasValue);
    }
}
