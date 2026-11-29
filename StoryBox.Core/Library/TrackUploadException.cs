namespace StoryBox.Core.Library;

public enum TrackUploadError
{
    InvalidName,
    AlreadyExists,
    AudiobookNotFound,
    TooLarge,
    DiskFull,
}

/// <summary>Expected upload failure with a German message for the user.</summary>
public sealed class TrackUploadException(TrackUploadError error, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public TrackUploadError Error { get; } = error;
}
