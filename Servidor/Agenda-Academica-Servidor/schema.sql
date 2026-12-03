PRAGMA foreign_keys = ON;
PRAGMA journal_mode = WAL;
CREATE TABLE IF NOT EXISTS users (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    email TEXT NOT NULL UNIQUE,
    password_hash TEXT NOT NULL,
    read_only INTEGER NOT NULL DEFAULT 0 CHECK (read_only IN (0, 1))
);
CREATE TABLE IF NOT EXISTS sessions (
    token_hash TEXT PRIMARY KEY,
    user_id TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    expires_at INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS sessions_expiry ON sessions(expires_at);
CREATE TABLE IF NOT EXISTS grants (
    owner TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    viewer TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    PRIMARY KEY(owner, viewer),
    CHECK(owner <> viewer)
);
CREATE INDEX IF NOT EXISTS grants_viewer ON grants(viewer);
CREATE TABLE IF NOT EXISTS subjects (
    id TEXT PRIMARY KEY,
    owner TEXT NOT NULL REFERENCES users(id),
    name TEXT NOT NULL,
    name_key TEXT NOT NULL,
    code TEXT NOT NULL DEFAULT '',
    UNIQUE(owner, id),
    UNIQUE(owner, name_key)
);
CREATE UNIQUE INDEX IF NOT EXISTS subjects_code_unique ON subjects(owner,code) WHERE code <> '';
CREATE TABLE IF NOT EXISTS activities (
    id TEXT PRIMARY KEY,
    owner TEXT NOT NULL REFERENCES users(id),
    subject TEXT NOT NULL,
    title TEXT NOT NULL,
    type TEXT NOT NULL CHECK(type IN ('Prueba','Control','Trabajo','Presentación','Proyecto','Otra')),
    priority TEXT NOT NULL CHECK(priority IN ('Alta','Media','Baja')),
    due TEXT NOT NULL,
    description TEXT NOT NULL DEFAULT '',
    completed INTEGER NOT NULL DEFAULT 0 CHECK(completed IN (0,1)),
    reminder TEXT NOT NULL DEFAULT '',
    FOREIGN KEY(owner,subject) REFERENCES subjects(owner,id),
    CHECK(reminder = '' OR reminder <= due)
);
CREATE INDEX IF NOT EXISTS activities_owner_due ON activities(owner,due);
CREATE TABLE IF NOT EXISTS history (
    id INTEGER PRIMARY KEY,
    owner TEXT NOT NULL REFERENCES users(id),
    actor TEXT NOT NULL REFERENCES users(id),
    subject_id TEXT REFERENCES subjects(id),
    activity_id TEXT REFERENCES activities(id),
    action TEXT NOT NULL CHECK(action IN ('new-activity','edit-activity','complete','reopen','new-subject','edit-subject')),
    reason TEXT NOT NULL DEFAULT '',
    at TEXT NOT NULL,
    before_json TEXT,
    after_json TEXT NOT NULL,
    CHECK ((subject_id IS NULL) <> (activity_id IS NULL))
);
CREATE INDEX IF NOT EXISTS history_owner_id ON history(owner,id DESC);
