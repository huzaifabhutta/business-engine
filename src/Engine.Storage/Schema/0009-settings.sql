-- The businesses whose settings are managed in the cloud, and the newest version of each. At a site it stays empty.
CREATE TABLE settings_versions (
  business_id {id} NOT NULL PRIMARY KEY,
  version BIGINT NOT NULL
);
--@ open settings_versions

-- The newest state of every settings row, and the version that it came with. PostgreSQL fills it. At a site it stays empty.
CREATE TABLE settings_changes (
  business_id {id} NOT NULL,
  table_name TEXT NOT NULL,
  row_key TEXT NOT NULL,
  site_id {id} NULL,
  version BIGINT NOT NULL,
  is_removed BIGINT NOT NULL,
  row_json TEXT NOT NULL,
  PRIMARY KEY (business_id, table_name, row_key)
);
CREATE INDEX settings_changes_by_version ON settings_changes (business_id, version);
--@ open settings_changes

-- The version that a site has. 0 means that the site manages its settings itself.
ALTER TABLE sync_state ADD COLUMN settings_version BIGINT NOT NULL DEFAULT 0;
ALTER TABLE sync_state ADD COLUMN is_receiving BIGINT NOT NULL DEFAULT 0;
ALTER TABLE sync_state ADD COLUMN settings_completed_at TEXT NULL;
