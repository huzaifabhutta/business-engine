-- Orders that customers asked a site for over the internet, and what became of them. Only in the cloud. Open ones still concern the site.
CREATE TABLE order_requests (
  order_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  state TEXT NOT NULL,
  is_open BIGINT NOT NULL,
  requested_at TEXT NOT NULL,
  answer_by TEXT NOT NULL,
  ended_at TEXT NULL,
  reason TEXT NULL,
  order_json TEXT NOT NULL
);
CREATE INDEX order_requests_open ON order_requests (business_id, site_id) WHERE is_open = 1;
--@ open order_requests

-- When a site last asked for them. Without that, it cannot get any.
ALTER TABLE sync_sites ADD COLUMN asked_at TEXT NULL;
