-- Copies of receipts that owners took from the cloud. A site numbers its own copies, so these must not be among them.
CREATE TABLE online_receipts (
  copy_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  document_id {id} NOT NULL,
  issued_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  user_id {id} NOT NULL,
  user_name TEXT NOT NULL
);
CREATE INDEX online_receipts_by_date ON online_receipts (business_id, site_id, business_date);
CREATE INDEX online_receipts_by_document ON online_receipts (document_id);
--@ protect online_receipts
