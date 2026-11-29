using Microsoft.Extensions.Logging.Abstractions;
using StoryBox.Core.Hardware;
using StoryBox.Core.Input;
using StoryBox.Core.Model;
using StoryBox.Core.Settings;
using StoryBox.Tests.TestDoubles;

namespace StoryBox.Tests.Hardware;

public class HardwareConfigurationTests
{
    private static readonly ButtonConfig Back = new(1, "Zurück", 5, true, ButtonAction.Seek, -30, null, null, null);
    private static readonly ButtonConfig Forward = new(2, "Vor", 6, true, ButtonAction.Seek, 30, null, null, null);

    private static HardwareConfiguration Config(params ButtonConfig[] buttons) => new(buttons, 17, 27, 25, 0);

    // --- Validator ---

    [Fact]
    public void DefaultConfiguration_IsValid() =>
        Assert.True(HardwareConfigurationValidator.Validate(Config(Back, Forward)).IsValid);

    [Theory]
    [InlineData(1)]  // out of range
    [InlineData(28)] // out of range
    [InlineData(10)] // SPI
    [InlineData(17)] // encoder A
    [InlineData(25)] // RFID reset
    public void InvalidOrDuplicatePin_IsRejected(int pin) =>
        Assert.False(HardwareConfigurationValidator.Validate(Config(Back with { Pin = pin })).IsValid);

    [Fact]
    public void DisabledButtons_MayNotSharePins() =>
        Assert.False(HardwareConfigurationValidator.Validate(
            Config(Back, Forward with { Pin = 5, Enabled = false })).IsValid);

    [Theory]
    [InlineData(ButtonAction.RestartBook, null)]   // action without hold time
    [InlineData(null, 5000)]                       // hold time without action
    [InlineData(ButtonAction.RestartBook, 100)]    // hold time too short
    public void InvalidLongPress_IsRejected(ButtonAction? action, int? holdMs) =>
        Assert.False(HardwareConfigurationValidator.Validate(
            Config(Back with { LongPressAction = action, LongPressMs = holdMs })).IsValid);

    [Fact]
    public void ParameterOutOfRange_IsRejected() =>
        Assert.False(HardwareConfigurationValidator.Validate(Config(Back with { ClickParam = 99_999 })).IsValid);

    [Fact]
    public void EmptyName_IsRejected() =>
        Assert.False(HardwareConfigurationValidator.Validate(Config(Back with { Name = " " })).IsValid);

    [Fact]
    public void I2cPin_IsOnlyAWarning()
    {
        var result = HardwareConfigurationValidator.Validate(Config(Back with { Pin = 2 }));

        Assert.True(result.IsValid);
        Assert.NotEmpty(result.Warnings);
    }

    // --- Service ---

    [Fact]
    public async Task Save_CreatesUpdatesDeletesButtons_SavesPins_AndRaisesChanged()
    {
        var (service, repository, settings) = await CreateServiceAsync();
        var changed = 0;
        service.Changed += (_, _) => changed++;

        var newButton = new ButtonConfig(0, " Play ", 13, true, ButtonAction.PlayPause, null, null, null, null);
        var result = await service.SaveAsync(
            new HardwareConfiguration([Back with { Pin = 16 }, newButton], 22, 23, 24, 1),
            CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Equal(1, changed);
        var saved = await repository.GetAllAsync(CancellationToken.None);
        Assert.Equal(
            [Back with { Pin = 16, Id = 0 }, newButton with { Name = "Play" }],
            saved.Select(b => b with { Id = 0 }));
        Assert.Contains(saved, b => b.Id == Back.Id);
        Assert.Equal(22, settings.Get(StoryBoxSettings.EncoderPinA));
        Assert.Equal(1, settings.Get(StoryBoxSettings.RfidChipSelect));
    }

    [Fact]
    public async Task Save_Invalid_ChangesNothing()
    {
        var (service, repository, settings) = await CreateServiceAsync();
        var changed = 0;
        service.Changed += (_, _) => changed++;

        var result = await service.SaveAsync(
            new HardwareConfiguration([Back with { Pin = 6 }, Forward], 22, 23, 24, 0), CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Equal(0, changed);
        Assert.Equal([Back, Forward], await repository.GetAllAsync(CancellationToken.None));
        Assert.Equal(17, settings.Get(StoryBoxSettings.EncoderPinA));
    }

    private static async Task<(HardwareConfigurationService, InMemoryButtonRepository, SettingsService)> CreateServiceAsync()
    {
        var repository = new InMemoryButtonRepository(Back, Forward);
        var settings = new SettingsService(new InMemorySettingsStore(), NullLogger<SettingsService>.Instance);
        await settings.InitializeAsync(CancellationToken.None);
        return (new HardwareConfigurationService(repository, settings), repository, settings);
    }

    // --- Gesture tracker ---

    [Fact]
    public void ShortPress_IsClick()
    {
        var tracker = new ButtonGestureTracker(1);

        tracker.OnDown();

        Assert.Equal(new ButtonClicked(1), tracker.OnUp());
    }

    [Fact]
    public void LongPress_FiresAtThreshold_AndSuppressesClick()
    {
        var tracker = new ButtonGestureTracker(1);
        tracker.OnDown();

        Assert.Equal(new ButtonLongPressed(1), tracker.OnHoldThresholdReached());
        Assert.Null(tracker.OnHoldThresholdReached());
        Assert.Null(tracker.OnUp());

        tracker.OnDown();
        Assert.Equal(new ButtonClicked(1), tracker.OnUp());
    }

    [Fact]
    public void ReleaseWithoutPress_IsIgnored() =>
        Assert.Null(new ButtonGestureTracker(1).OnUp());
}
