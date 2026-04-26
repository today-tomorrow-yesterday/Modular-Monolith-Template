using Modules.SampleShipments.Presentation.Endpoints.Shipments;
using ModularTemplate.Presentation.Endpoints;

namespace Modules.SampleShipments.Presentation.Endpoints;

public sealed class SampleShipmentsModuleEndpoints : ModuleEndpoints
{
    public override string ModulePrefix => "sampleshipments";

    public override string ModuleName => "SampleShipments Module";

    protected override IEnumerable<(string ResourcePath, string Tag, IResourceEndpoints Endpoints)> GetResources()
    {
        yield return ("shipments", "Shipments", new ShipmentsEndpoints());
    }
}
