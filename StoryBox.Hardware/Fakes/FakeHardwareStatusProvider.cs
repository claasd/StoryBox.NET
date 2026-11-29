using StoryBox.Core;
using StoryBox.Core.Hardware;

namespace StoryBox.Hardware.Fakes;

internal sealed class FakeHardwareStatusProvider : IHardwareStatusProvider
{
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    // Created on access, so the texts follow the current language.
    public IReadOnlyList<HardwareComponentStatus> Current =>
        [new HardwareComponentStatus(CoreText.Get("Hw.Component.Simulation"), true, CoreText.Get("Hw.Simulation.Active"))];
}
