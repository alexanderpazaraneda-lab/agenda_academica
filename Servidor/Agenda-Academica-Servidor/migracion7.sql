ALTER TABLE profiles ADD COLUMN locked_until INTEGER NOT NULL DEFAULT 0 CHECK(locked_until >= 0);
UPDATE profiles SET failed=0;
