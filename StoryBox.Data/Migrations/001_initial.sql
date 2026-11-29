-- Initial schema.
-- Conventions: timestamps as ISO-8601 TEXT (UTC), durations in milliseconds, booleans as 0/1, enums by name.

CREATE TABLE Audiobook (
    Id         INTEGER PRIMARY KEY,
    Name       TEXT    NOT NULL,
    FolderName TEXT    NOT NULL COLLATE NOCASE UNIQUE,
    CreatedAt  TEXT    NOT NULL
);

CREATE TABLE Card (
    Id          INTEGER PRIMARY KEY,
    Uid         TEXT    NOT NULL UNIQUE,
    AudiobookId INTEGER NULL REFERENCES Audiobook (Id) ON DELETE SET NULL,
    LastSeenAt  TEXT    NOT NULL
);

CREATE INDEX IX_Card_AudiobookId ON Card (AudiobookId);

CREATE TABLE PlaybackState (
    AudiobookId INTEGER PRIMARY KEY REFERENCES Audiobook (Id) ON DELETE CASCADE,
    CurrentFile TEXT    NOT NULL,
    PositionMs  INTEGER NOT NULL,
    IsCompleted INTEGER NOT NULL DEFAULT 0,
    UpdatedAt   TEXT    NOT NULL
);

CREATE TABLE Setting (
    Key   TEXT PRIMARY KEY,
    Value TEXT NOT NULL
);

-- Pin is intentionally not UNIQUE: conflicts are validated by the application, so pins can be swapped.
CREATE TABLE Button (
    Id              INTEGER PRIMARY KEY,
    Name            TEXT    NOT NULL,
    Pin             INTEGER NOT NULL,
    Enabled         INTEGER NOT NULL DEFAULT 1,
    ClickAction     TEXT    NULL,
    ClickParam      INTEGER NULL,
    LongPressAction TEXT    NULL,
    LongPressMs     INTEGER NULL,
    LongPressParam  INTEGER NULL
);

INSERT INTO Button (Name, Pin, Enabled, ClickAction, ClickParam)
VALUES ('Zurück', 5, 1, 'Seek', -30),
       ('Vor',    6, 1, 'Seek',  30);
