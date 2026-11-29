using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StoryBox.Core.Commands;
using StoryBox.Core.Hardware;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;

namespace StoryBox.Core.Input;

/// <summary>
/// Subscribes to the <see cref="IInputSource"/> and enqueues the mapped commands.
/// </summary>
public sealed class InputBridge(
    IInputSource inputSource,
    IButtonRepository buttonRepository,
    IHardwareConfigurationService hardwareConfiguration,
    InputCommandMapper mapper,
    ICommandQueue queue,
    ILogger<InputBridge> logger) : IHostedService
{
    private volatile IReadOnlyDictionary<int, ButtonConfig> _buttons = new Dictionary<int, ButtonConfig>();

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await ReloadButtonsAsync(cancellationToken);
        inputSource.InputReceived += OnInputReceived;
        hardwareConfiguration.Changed += OnHardwareConfigurationChanged;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        inputSource.InputReceived -= OnInputReceived;
        hardwareConfiguration.Changed -= OnHardwareConfigurationChanged;
        return Task.CompletedTask;
    }

    /// <summary>Re-reads the button configuration (call after changes in the UI).</summary>
    public async Task ReloadButtonsAsync(CancellationToken cancellationToken)
    {
        var buttons = await buttonRepository.GetAllAsync(cancellationToken);
        _buttons = buttons.ToDictionary(b => b.Id);
    }

    private async void OnHardwareConfigurationChanged(object? sender, EventArgs e)
    {
        try
        {
            await ReloadButtonsAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Reloading the button configuration failed");
        }
    }

    private void OnInputReceived(object? sender, InputEvent inputEvent)
    {
        var command = mapper.Map(inputEvent, _buttons);
        if (command is null)
        {
            logger.LogDebug("No action bound to {Input}", inputEvent);
            return;
        }

        queue.TryEnqueue(command);
    }
}
