using StoryBox.Core.Hardware;

namespace StoryBox.Hardware.Fakes;

internal sealed class FakeHardwareStatusProvider : IHardwareStatusProvider
{
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public IReadOnlyList<HardwareComponentStatus> Current { get; } =
        [new HardwareComponentStatus("Simulation", true, "Simulierte Hardware aktiv")];
}
