-- What an owner should notice. The amount is zero for duplicate receipts.
CREATE TABLE exception_entries (
  entry_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  kind TEXT NOT NULL,
  amount_paisa BIGINT NOT NULL,
  subject_id {id} NOT NULL,
  reason TEXT NULL,
  occurred_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  user_id {id} NOT NULL,
  user_name TEXT NOT NULL
);
CREATE INDEX exception_entries_by_date ON exception_entries (business_id, site_id, business_date);
--@ protect exception_entries
--@ dated exception_entries
