CREATE TABLE site_settings (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  version BIGINT NOT NULL,
  settings_json TEXT NOT NULL,
  applied_at TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, version)
);
--@ protect site_settings

CREATE TABLE audit_entries (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  node_id {id} NOT NULL,
  sequence BIGINT NOT NULL,
  written_at TEXT NOT NULL,
  user_id {id} NOT NULL,
  device_id {id} NOT NULL,
  command_id {id} NOT NULL,
  action TEXT NOT NULL,
  subject_id {id} NULL,
  details_json TEXT NOT NULL,
  previous_fingerprint TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, node_id, sequence)
);
CREATE INDEX audit_entries_by_subject ON audit_entries (business_id, subject_id);
--@ protect audit_entries

-- Where each chain ends, so that a missing last entry is noticed.
CREATE TABLE audit_ends (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  node_id {id} NOT NULL,
  sequence BIGINT NOT NULL,
  fingerprint TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, node_id)
);
--@ open audit_ends
