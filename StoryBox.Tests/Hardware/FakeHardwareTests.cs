using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StoryBox.Core.Hardware;
using StoryBox.Hardware;
using StoryBox.Hardware.Fakes;

namespace StoryBox.Tests.Hardware;

public class FakeHardwareTests
{
    [Fact]
    public void FakeRfidReader_ReturnsNormalizedUid_WhileCardIsPlaced()
    {
        var reader = new FakeRfidReader();

        reader.PlaceCard(" 04a1b2c3 ");

        Assert.Equal("04A1B2C3", reader.ReadCardUid());
    }

    [Fact]
    public void FakeRfidReader_ReturnsNull_AfterCardIsRemoved()
    {
        var reader = new FakeRfidReader();
        reader.PlaceCard("04A1B2C3");

        reader.RemoveCard();

        Assert.Null(reader.ReadCardUid());
    }

    [Fact]
    public void FakeInputSource_RaisesEvents_InOrder()
    {
        var source = new FakeInputSource();
        var received = new List<InputEvent>();
        source.InputReceived += (_, e) => received.Add(e);

        source.Click(1);
        source.LongPress(2);
        source.Rotate(-3);
        source.Rotate(0);

        Assert.Equal(
            [new ButtonClicked(1), new ButtonLongPressed(2), new EncoderRotated(-3)],
            received);
    }

    [Fact]
    public void AddStoryBoxHardware_WithFakes_RegistersSameInstanceForInterfaceAndFake()
    {
        using var provider = BuildProvider(useFakes: true);

        Assert.Same(provider.GetRequiredService<FakeRfidReader>(), provider.GetRequiredService<IRfidReader>());
        Assert.Same(provider.GetRequiredService<FakeInputSource>(), provider.GetRequiredService<IInputSource>());
    }

    [Fact]
    public void AddStoryBoxHardware_WithoutFakes_RegistersSwitchableRfidReader()
    {
        using var provider = BuildProvider(useFakes: false);

        Assert.IsType<StoryBox.Hardware.Rfid.SwitchableRfidReader>(provider.GetRequiredService<IRfidReader>());
        Assert.Null(provider.GetRequiredService<IRfidReader>().ReadCardUid());
    }

    private static ServiceProvider BuildProvider(bool useFakes)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Hardware:UseFakes"] = useFakes.ToString() })
            .Build();

        return new ServiceCollection()
            .AddStoryBoxHardware(configuration)
            .BuildServiceProvider();
    }
}
