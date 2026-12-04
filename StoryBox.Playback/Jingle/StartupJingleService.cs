using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StoryBox.Core.Hardware;
using StoryBox.Core.Playback;
using StoryBox.Core.Settings;

namespace StoryBox.Playback.Jingle;

/// <summary>
/// Plays the selected startup jingle (<c>Jingle/jingle-N.mp3</c> next to the application) once everything has started and only then lets the RFID monitor read cards
/// (<see cref="StartupGate"/>). Can be switched off (<see cref="StoryBoxSettings.StartupJingle"/>).
/// Not used with the simulated player. The gate is opened at the latest after <see cref="MaxWait"/>.
/// </summary>
internal sealed class StartupJingleService : IHostedService
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(10);

    private readonly IAudioPlayer _player;
    private readonly ISettingsReader _settings;
    private readonly StartupGate _gate;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<StartupJingleService> _logger;
    private readonly bool _enabled;
    private CancellationTokenRegistration _startedRegistration;

    public StartupJingleService(
        IAudioPlayer player,
        ISettingsReader settings,
        StartupGate gate,
        IHostApplicationLifetime lifetime,
        IOptions<PlaybackOptions> options,
        ILogger<StartupJingleService> logger)
    {
        _player = player;
        _settings = settings;
        _gate = gate;
        _lifetime = lifetime;
        _logger = logger;
        _enabled = !options.Value.Simulate;

        // Constructed before any hosted service starts: the RFID monitor waits from the beginning.
        if (_enabled)
        {
            _gate.Hold();
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_enabled)
        {
            _startedRegistration = _lifetime.ApplicationStarted.Register(() => _ = Task.Run(PlayAsync));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _startedRegistration.Dispose();
        _gate.Open();
        return Task.CompletedTask;
    }

    private async Task PlayAsync()
    {
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnEnded(object? sender, EventArgs e) => ended.TrySetResult();

        try
        {
            // Read here (not in the constructor): the settings are loaded once the application has started.
            var jingle = _settings.Get(StoryBoxSettings.StartupJingle);
            if (jingle == "off")
            {
                _logger.LogInformation("Startup jingle switched off");
                return;
            }

            var path = Path.Combine(AppContext.BaseDirectory, "Jingle", $"jingle-{jingle}.mp3");
            if (!File.Exists(path))
            {
                _logger.LogWarning("Startup jingle {Path} not found", path);
                return;
            }

            _player.EndReached += OnEnded;
            using var timeout = new CancellationTokenSource(MaxWait);
            await _player.OpenAsync(path, timeout.Token);
            _player.Play();
            _gate.MarkStarted();
            await ended.Task.WaitAsync(timeout.Token);
            _logger.LogInformation("Startup jingle played");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Startup jingle could not be played");
        }
        finally
        {
            _player.EndReached -= OnEnded;
            if (!ended.Task.IsCompleted)
            {
                _player.Stop();
            }

            _gate.Open();
            _logger.LogInformation("Box ready, reading cards");
        }
    }
}
