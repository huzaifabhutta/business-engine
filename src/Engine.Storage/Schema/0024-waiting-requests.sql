-- Orders from the internet that wait at the site: for the staff, or until the cloud confirms their answer. The cloud can always tell them again.
CREATE TABLE waiting_requests (
  order_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  requested_at TEXT NOT NULL,
  answer_by TEXT NOT NULL,
  order_json TEXT NOT NULL,
  is_accepted BIGINT NULL,
  reason TEXT NULL,
  user_id {id} NULL
);
--@ open waiting_requests
