namespace StoryBox.Core.Model;

/// <param name="FolderName">Folder name relative to the library root.</param>
public sealed record Audiobook(int Id, string Name, string FolderName, DateTimeOffset CreatedAt);
