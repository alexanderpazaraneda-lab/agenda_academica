CREATE TABLE alarms (
    activity TEXT PRIMARY KEY REFERENCES activities(id) ON DELETE CASCADE,
    recipient TEXT NOT NULL REFERENCES users(id),
    scheduled_at INTEGER NOT NULL,
    lead_minutes INTEGER NOT NULL CHECK(lead_minutes >= 0),
    status TEXT NOT NULL CHECK(status IN ('pending','read','cancelled','disabled')),
    generation TEXT NOT NULL,
    notified_at INTEGER,
    read_at INTEGER
);
CREATE INDEX alarms_inbox ON alarms(recipient,status,scheduled_at);
CREATE TABLE student_access_events (
    id INTEGER PRIMARY KEY,
    student TEXT NOT NULL REFERENCES users(id),
    actor TEXT NOT NULL REFERENCES users(id),
    action TEXT NOT NULL CHECK(action IN ('block','activate')),
    reason TEXT NOT NULL,
    at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX student_access_history ON student_access_events(student,id DESC);
