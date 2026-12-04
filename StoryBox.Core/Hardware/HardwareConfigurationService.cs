using System.Globalization;
using StoryBox.Core.Persistence;
using StoryBox.Core.Settings;

namespace StoryBox.Core.Hardware;

public sealed class HardwareConfigurationService(IButtonRepository buttons, ISettingsService settings)
    : IHardwareConfigurationService
{
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    public event EventHandler? Changed;

    public async Task<HardwareConfiguration> GetAsync(CancellationToken cancellationToken) =>
        new(
            await buttons.GetAllAsync(cancellationToken),
            settings.Get(StoryBoxSettings.EncoderPinA),
            settings.Get(StoryBoxSettings.EncoderPinB),
            settings.Get(StoryBoxSettings.RfidResetPin),
            settings.Get(StoryBoxSettings.RfidChipSelect),
            settings.Get(StoryBoxSettings.StatusLedPin) is var led and > 0 ? led : null);

    public async Task<HardwareValidationResult> SaveAsync(
        HardwareConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var validation = HardwareConfigurationValidator.Validate(configuration);
        if (!validation.IsValid)
        {
            return validation;
        }

        await _saveLock.WaitAsync(cancellationToken);
        try
        {
            // Pins first: if the settings are rejected, the buttons stay unchanged.
            var settingsResult = await settings.UpdateAsync(
                new Dictionary<SettingDefinition, string>
                {
                    [StoryBoxSettings.EncoderPinA] = Format(configuration.EncoderPinA),
                    [StoryBoxSettings.EncoderPinB] = Format(configuration.EncoderPinB),
                    [StoryBoxSettings.RfidResetPin] = Format(configuration.RfidResetPin),
                    [StoryBoxSettings.RfidChipSelect] = Format(configuration.RfidChipSelect),
                    [StoryBoxSettings.StatusLedPin] = Format(configuration.StatusLedPin ?? 0),
                },
                cancellationToken);
            if (!settingsResult.Success)
            {
                return new HardwareValidationResult(
                    [.. settingsResult.FieldErrors.Values, .. settingsResult.GeneralErrors], validation.Warnings);
            }

            await SaveButtonsAsync(configuration, cancellationToken);
        }
        finally
        {
            _saveLock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return validation;
    }

    private async Task SaveButtonsAsync(HardwareConfiguration configuration, CancellationToken cancellationToken)
    {
        var existingIds = (await buttons.GetAllAsync(cancellationToken)).Select(b => b.Id).ToHashSet();
        var keptIds = configuration.Buttons.Where(b => b.Id > 0).Select(b => b.Id).ToHashSet();

        foreach (var id in existingIds.Except(keptIds))
        {
            await buttons.DeleteAsync(id, cancellationToken);
        }

        foreach (var button in configuration.Buttons)
        {
            var normalized = button with { Name = button.Name.Trim() };
            if (button.Id > 0 && existingIds.Contains(button.Id))
            {
                await buttons.UpdateAsync(normalized, cancellationToken);
            }
            else
            {
                await buttons.CreateAsync(normalized, cancellationToken);
            }
        }
    }

    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);
}
