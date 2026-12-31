-- Finds what happened at a site between two moments. With the action and the person in it, nothing else is read for what is not wanted.
CREATE INDEX audit_entries_by_time ON audit_entries (business_id, site_id, written_at, action, user_id);
