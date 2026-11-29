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
        value.TotalHours >= 1 ? value.ToString(@"h\:mm\:ss") : value.ToString(@"m\:ss");

    public static string ToDisplayText(this PlaybackStatus status, IStringLocalizer localizer) =>
        localizer[$"Status.{status}"];

    /// <summary>"StoryBox – {page}"</summary>
    public static string PageTitle(this IStringLocalizer localizer, string pageKey) =>
        localizer["Common.PageTitle", localizer[pageKey]];
}
