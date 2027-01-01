-- What opens the backup files of a site, encrypted with a key that is not in this database. Older ones stay, because older files need them.
-- At a site it stays empty.
CREATE TABLE site_recovery_keys (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  key_hash TEXT NOT NULL,
  sealed_key TEXT NOT NULL,
  received_at TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, key_hash)
);
--@ protect site_recovery_keys
--@ listed site_recovery_keys
