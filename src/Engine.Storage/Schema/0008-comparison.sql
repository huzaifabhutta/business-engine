-- When a site and the cloud were last compared, and what was different. At a site it stays empty.
ALTER TABLE sync_sites ADD COLUMN compared_at TEXT NULL;
ALTER TABLE sync_sites ADD COLUMN differences_json TEXT NULL;
