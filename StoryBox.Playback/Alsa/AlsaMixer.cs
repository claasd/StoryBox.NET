using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace StoryBox.Playback.Alsa;

/// <summary>
/// Sets the hardware playback controls of an ALSA sound card to 100 % and unmutes them (via <c>amixer</c>),
/// so the volume is only controlled by StoryBox. Capture controls are not touched.
/// </summary>
public sealed partial class AlsaMixer(ILogger<AlsaMixer> logger)
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Card of an ALSA device id, e.g. <c>plughw:CARD=UACDemoV10,DEV=0</c> → <c>UACDemoV10</c>,
    /// <c>hw:1,0</c> → <c>1</c>. <c>null</c> if the id names no card (e.g. <c>default</c>).
    /// </summary>
    public static string? GetCard(string deviceId)
    {
        var match = CardRegex().Match(deviceId);
        if (match.Success)
        {
            return match.Groups["card"].Value;
        }

        match = NumericCardRegex().Match(deviceId);
        return match.Success ? match.Groups["card"].Value : null;
    }

    /// <summary>Names of controls (with index) that have a playback volume or playback switch.</summary>
    public static IReadOnlyList<string> ParsePlaybackControls(string scontents)
    {
        var controls = new List<string>();
        string? current = null;

        foreach (var line in scontents.Split('\n'))
        {
            var header = ControlHeaderRegex().Match(line);
            if (header.Success)
            {
                current = $"{header.Groups["name"].Value},{header.Groups["index"].Value}";
                continue;
            }

            if (current is not null && line.TrimStart().StartsWith("Capabilities:", StringComparison.Ordinal))
            {
                var capabilities = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (capabilities.Any(c => c is "pvolume" or "pswitch" or "volume" or "switch"))
                {
                    controls.Add(current);
                }

                current = null;
            }
        }

        return controls;
    }

    public async Task SetFullVolumeAsync(string deviceId, CancellationToken cancellationToken)
    {
        if (GetCard(deviceId) is not { } card)
        {
            logger.LogDebug("Audio device {Device} names no sound card, hardware volume not changed", deviceId);
            return;
        }

        var contents = await RunAsync(["-c", card, "scontents"], cancellationToken);
        if (contents is null)
        {
            return;
        }

        var controls = ParsePlaybackControls(contents);
        foreach (var control in controls)
        {
            await RunAsync(["-q", "-c", card, "sset", control, "playback", "100%", "unmute"], cancellationToken);
        }

        logger.LogInformation(
            "Hardware volume of sound card {Card} set to 100 % ({Controls})", card, string.Join(", ", controls));
    }

    /// <returns>Standard output, or <c>null</c> if amixer failed.</returns>
    private async Task<string?> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo("amixer")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("amixer could not be started.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(CommandTimeout);

            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);

            if (process.ExitCode != 0)
            {
                logger.LogWarning("amixer {Arguments} failed: {Error}", string.Join(' ', arguments), (await error).Trim());
                return null;
            }

            return await output;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or OperationCanceledException)
        {
            logger.LogWarning(ex, "amixer {Arguments} could not be run (package alsa-utils installed?)", string.Join(' ', arguments));
            return null;
        }
    }

    [GeneratedRegex(@"CARD=(?<card>[^,]+)")]
    private static partial Regex CardRegex();

    [GeneratedRegex(@"^\w*hw:(?<card>\d+)")]
    private static partial Regex NumericCardRegex();

    [GeneratedRegex(@"^Simple mixer control '(?<name>.+)',(?<index>\d+)\s*$")]
    private static partial Regex ControlHeaderRegex();
}
