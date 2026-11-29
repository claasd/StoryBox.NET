using Microsoft.Extensions.Logging.Abstractions;
using StoryBox.Core.Settings;
using StoryBox.Tests.TestDoubles;

namespace StoryBox.Tests.Settings;

public class SettingsServiceTests
{
    private readonly InMemorySettingsStore _store = new();
    private readonly SettingsService _service;

    public SettingsServiceTests() => _service = new SettingsService(_store, NullLogger<SettingsService>.Instance);

    [Fact]
    public async Task Get_ReturnsDefault_WhenNotStored()
    {
        await _service.InitializeAsync(CancellationToken.None);

        Assert.Equal(80, _service.Get(StoryBoxSettings.MaxVolume));
    }

    [Fact]
    public async Task Initialize_IgnoresInvalidAndUnknownValues()
    {
        _store.Values[StoryBoxSettings.MaxVolume.Key] = "abc";
        _store.Values[StoryBoxSettings.VolumeStep.Key] = "10";
        _store.Values["unknown.key"] = "1";

        await _service.InitializeAsync(CancellationToken.None);

        Assert.Equal(80, _service.Get(StoryBoxSettings.MaxVolume));
        Assert.Equal(10, _service.Get(StoryBoxSettings.VolumeStep));
        Assert.DoesNotContain("unknown.key", _service.Snapshot.Values.Keys);
    }

    [Fact]
    public async Task Update_PersistsAndRaisesEvent()
    {
        await _service.InitializeAsync(CancellationToken.None);
        IReadOnlyCollection<string>? changedKeys = null;
        _service.SettingsChanged += (_, e) => changedKeys = e.Keys;

        var result = await _service.UpdateAsync(
            new Dictionary<SettingDefinition, string> { [StoryBoxSettings.VolumeStep] = " 7 " },
            CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(7, _service.Get(StoryBoxSettings.VolumeStep));
        Assert.Equal("7", _store.Values[StoryBoxSettings.VolumeStep.Key]);
        Assert.Equal([StoryBoxSettings.VolumeStep.Key], changedKeys);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("26")]
    public async Task Update_RejectsInvalidValue(string value)
    {
        await _service.InitializeAsync(CancellationToken.None);

        var result = await _service.UpdateAsync(
            new Dictionary<SettingDefinition, string> { [StoryBoxSettings.VolumeStep] = value },
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains(StoryBoxSettings.VolumeStep.Key, result.FieldErrors.Keys);
        Assert.Equal(0, _store.SaveCount);
    }

    [Fact]
    public async Task Update_RejectsMinGreaterThanMax_AndKeepsOldValues()
    {
        await _service.InitializeAsync(CancellationToken.None);

        var result = await _service.UpdateAsync(
            new Dictionary<SettingDefinition, string> { [StoryBoxSettings.MinVolume] = "90" },
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.NotEmpty(result.GeneralErrors);
        Assert.Equal(0, _service.Get(StoryBoxSettings.MinVolume));
        Assert.Equal(0, _store.SaveCount);
    }

    [Fact]
    public async Task Update_AcceptsConsistentChangeOfSeveralValues()
    {
        await _service.InitializeAsync(CancellationToken.None);

        // Each value alone would be inconsistent with the current values.
        var result = await _service.UpdateAsync(
            new Dictionary<SettingDefinition, string>
            {
                [StoryBoxSettings.MinVolume] = "85",
                [StoryBoxSettings.MaxVolume] = "95",
                [StoryBoxSettings.DefaultVolume] = "90",
            },
            CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(1, _store.SaveCount);
    }

    [Fact]
    public async Task Update_RejectsDuplicatePins()
    {
        await _service.InitializeAsync(CancellationToken.None);

        var result = await _service.UpdateAsync(
            new Dictionary<SettingDefinition, string> { [StoryBoxSettings.EncoderPinB] = "17" },
            CancellationToken.None);

        Assert.False(result.Success);
    }
}
