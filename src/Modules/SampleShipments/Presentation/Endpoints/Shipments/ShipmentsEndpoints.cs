using ModularTemplate.Presentation.Endpoints;

namespace Modules.SampleShipments.Presentation.Endpoints.Shipments;

internal sealed class ShipmentsEndpoints : ResourceEndpoints
{
    protected override IEndpoint[] Endpoints =>
    [
        new V1.CreateShipmentEndpoint(),
        new V1.GetShipmentEndpoint(),
        new V1.GetShipmentsEndpoint(),
        new V1.AddPackageToShipmentEndpoint(),
        new V1.UpdateShipmentStatusEndpoint(),
        new V1.CancelShipmentEndpoint()
    ];
}
