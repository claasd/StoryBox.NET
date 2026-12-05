using StoryBox.Core.Commands;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;

namespace StoryBox.Core.Library;

/// <param name="State">Saved progress; <c>null</c> = not started yet.</param>
public sealed record AudiobookOverview(Audiobook Audiobook, IReadOnlyList<string> Tracks, PlaybackState? State)
{
    /// <summary>Short names for display, same order as <see cref="Tracks"/>.</summary>
    public IReadOnlyList<string> TrackDisplayNames { get; } = TrackNames.ToDisplayNames(Tracks);

    /// <summary>1-based number of the current track, or <c>null</c> if not started or completed.</summary>
    public int? CurrentTrackNumber
    {
        get
        {
            if (State is not { IsCompleted: false } state)
            {
                return null;
            }

            for (var i = 0; i < Tracks.Count; i++)
            {
                if (Tracks[i] == state.CurrentFile)
                {
                    return i + 1;
                }
            }

            return null;
        }
    }
}

/// <summary>
/// Manages audiobooks (database entry + folder on disk). User errors are reported as
/// <see cref="InvalidOperationException"/> with a German message.
/// </summary>
public sealed class AudiobookService(
    IAudiobookRepository audiobooks,
    IPlaybackStateRepository playbackStates,
    IAudiobookLibrary library,
    ICommandQueue queue)
{
    public async Task<IReadOnlyList<AudiobookOverview>> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var result = new List<AudiobookOverview>();
        foreach (var audiobook in await audiobooks.GetAllAsync(cancellationToken))
        {
            result.Add(new AudiobookOverview(
                audiobook,
                library.GetTracks(audiobook.FolderName),
                await playbackStates.GetAsync(audiobook.Id, cancellationToken)));
        }

        return result;
    }

    public async Task<AudiobookOverview?> GetOverviewAsync(int id, CancellationToken cancellationToken) =>
        await audiobooks.GetByIdAsync(id, cancellationToken) is { } audiobook
            ? new AudiobookOverview(
                audiobook,
                library.GetTracks(audiobook.FolderName),
                await playbackStates.GetAsync(audiobook.Id, cancellationToken))
            : null;

    /// <summary>Folders on disk that have no audiobook entry yet.</summary>
    public async Task<IReadOnlyList<string>> GetUnassignedFoldersAsync(CancellationToken cancellationToken)
    {
        var known = (await audiobooks.GetAllAsync(cancellationToken))
            .Select(a => a.FolderName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return [.. library.GetFolders().Where(f => !known.Contains(f) && FolderNames.Validate(f) is null)];
    }

    /// <summary>Creates the audiobook and its folder (an existing folder is reused).</summary>
    public async Task<Audiobook> CreateAsync(string name, string folderName, CancellationToken cancellationToken)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            throw new InvalidOperationException(CoreText.Get("Audiobook.NameMissing"));
        }

        if (FolderNames.Validate(folderName) is { } error)
        {
            throw new InvalidOperationException(error);
        }

        if (await audiobooks.GetByFolderNameAsync(folderName, cancellationToken) is not null)
        {
            throw new InvalidOperationException(CoreText.Format("Audiobook.FolderInUse", folderName));
        }

        library.CreateFolder(folderName);
        return await audiobooks.CreateAsync(name, folderName, cancellationToken);
    }

    public async Task RenameAsync(int id, string name, CancellationToken cancellationToken)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            throw new InvalidOperationException(CoreText.Get("Audiobook.NameMissing"));
        }

        await audiobooks.RenameAsync(id, name, cancellationToken);
    }

    /// <summary>Uploads a track into the folder of the audiobook.</summary>
    /// <exception cref="TrackUploadException">See <see cref="IAudiobookLibrary.SaveTrackAsync"/>.</exception>
    public async Task AddTrackAsync(
        int id,
        string fileName,
        Stream content,
        long? length,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        var audiobook = await audiobooks.GetByIdAsync(id, cancellationToken)
            ?? throw new TrackUploadException(TrackUploadError.AudiobookNotFound, CoreText.Get("Audiobook.NotFound"));

        await library.SaveTrackAsync(audiobook.FolderName, fileName, content, length, overwrite, cancellationToken);
    }

    public Task ResetProgressAsync(int id, CancellationToken cancellationToken) =>
        playbackStates.ResetAsync(id, cancellationToken);

    /// <summary>
    /// Stops playback if needed, deletes the folder with all files and then the database entry.
    /// If the folder cannot be deleted, the audiobook is kept.
    /// </summary>
    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var audiobook = await audiobooks.GetByIdAsync(id, cancellationToken);
        if (audiobook is null)
        {
            return;
        }

        await queue.EnqueueAndWaitAsync(new UnloadAudiobook(id), cancellationToken);

        try
        {
            library.DeleteFolder(audiobook.FolderName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                CoreText.Format("Audiobook.DeleteFailed", audiobook.FolderName, ex.Message), ex);
        }

        await audiobooks.DeleteAsync(id, cancellationToken);
    }
}
