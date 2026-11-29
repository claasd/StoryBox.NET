namespace StoryBox.Core.Model;

public sealed record Card(int Id, string Uid, int? AudiobookId, DateTimeOffset LastSeenAt);
