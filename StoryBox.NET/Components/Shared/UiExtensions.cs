using Microsoft.Extensions.Localization;
using MudBlazor;
using StoryBox.Core.Playback;

namespace StoryBox.NET.Components.Shared;

public static class UiExtensions
{
    /// <summary>Shows a yes/cancel dialog.</summary>
    public static async Task<bool> ConfirmAsync(
        this IDialogService dialogs,
        IStringLocalizer localizer,
        string title,
        string message,
        string yesText)
    {
        var result = await dialogs.ShowMessageBoxAsync(title, message, yesText: yesText, cancelText: localizer["Common.Cancel"]);
        return result == true;
    }

    /// <summary>Runs an action and shows errors as snackbar instead of breaking the circuit.</summary>
    public static async Task<bool> TryRunAsync(this ISnackbar snackbar, Func<Task> action, string? successMessage = null)
    {
        try
        {
            await action();
            if (successMessage is not null)
            {
                snackbar.Add(successMessage, Severity.Success);
            }

            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            snackbar.Add(ex.Message, Severity.Error);
            return false;
        }
    }

    public static string Format(this TimeSpan value) =>
        value.TotalHours >= 1 ? $"{(int)value.TotalHours}:{value:mm\\:ss}" : value.ToString(@"m\:ss");

    /// <summary>File size, e.g. <c>340 MB</c> or <c>18,2 GB</c> (current culture).</summary>
    public static string FormatBytes(this long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0} MB",
        >= 1L << 10 => $"{bytes / (double)(1L << 10):0} KB",
        _ => $"{bytes} B",
    };

    public static string ToDisplayText(this PlaybackStatus status, IStringLocalizer localizer) =>
        localizer[$"Status.{status}"];
}
