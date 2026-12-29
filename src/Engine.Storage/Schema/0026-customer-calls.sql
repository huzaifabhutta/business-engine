-- Customers who called the staff from their phone. The cloud has the list, and a site a copy of what is open.
CREATE TABLE customer_calls (
  call_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  called_at TEXT NOT NULL,
  ends_at TEXT NOT NULL,
  ended_at TEXT NULL,
  call_json TEXT NOT NULL
);
CREATE INDEX customer_calls_of_site ON customer_calls (business_id, site_id, ends_at);
--@ open customer_calls
