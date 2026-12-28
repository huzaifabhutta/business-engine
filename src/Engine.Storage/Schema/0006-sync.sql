-- What the site still has to send to the cloud. In the cloud it stays empty.
CREATE TABLE outbox (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  number BIGINT NOT NULL,
  table_name TEXT NOT NULL,
  is_removed BIGINT NOT NULL,
  row_json TEXT NOT NULL,
  is_end BIGINT NOT NULL,
  PRIMARY KEY (business_id, site_id, number)
);
--@ open outbox

-- One row for a site that is connected to the cloud.
CREATE TABLE sync_state (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  confirmed_number BIGINT NOT NULL,
  copy_starts_at BIGINT NULL,
  last_success_at TEXT NULL,
  problem TEXT NULL,
  compared_at TEXT NULL,
  difference_count BIGINT NOT NULL,
  PRIMARY KEY (business_id, site_id)
);
--@ open sync_state
