-- What the program sees of its computer. It is written again now and then, and support sees it in the cloud.
CREATE TABLE site_health (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  node_id {id} NOT NULL,
  program_version TEXT NOT NULL,
  free_bytes BIGINT NULL,
  last_backup_at TEXT NULL,
  backup_problem TEXT NULL,
  error_count BIGINT NOT NULL,
  noted_at TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, node_id)
);
--@ open site_health
