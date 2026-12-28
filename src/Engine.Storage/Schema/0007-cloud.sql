-- The sites that may send records to this cloud, and how far each one is. At a site it stays empty.
CREATE TABLE sync_sites (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  key_hash TEXT NOT NULL,
  node_id {id} NULL,
  last_number BIGINT NOT NULL,
  last_fingerprint TEXT NOT NULL,
  is_complete BIGINT NOT NULL,
  received_at TEXT NULL,
  PRIMARY KEY (business_id, site_id)
);
--@ open sync_sites
