-- The time comes before the site now. Otherwise this index begins like the key of the table, and a new database may use it to look for one entry,
-- which means that it reads all entries of the site.
DROP INDEX audit_entries_by_time;
CREATE INDEX audit_entries_by_time ON audit_entries (business_id, written_at, site_id, action, user_id);
