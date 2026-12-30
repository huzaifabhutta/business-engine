-- Invoices that were made before their money was there, and how far they are. All other documents were paid when they were made.
CREATE TABLE invoice_states (
  document_id {id} NOT NULL PRIMARY KEY REFERENCES documents (document_id),
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  state TEXT NOT NULL,
  due_paisa BIGINT NOT NULL,
  changed_at TEXT NOT NULL
);
CREATE INDEX invoice_states_of_site ON invoice_states (business_id, site_id, state);
--@ open invoice_states
-- The money of these documents, on the day when it came.
CREATE TABLE received_payments (
  document_id {id} NOT NULL REFERENCES documents (document_id),
  position BIGINT NOT NULL,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  business_date TEXT NOT NULL,
  method TEXT NOT NULL,
  amount_paisa BIGINT NOT NULL,
  reference TEXT NULL,
  received_at TEXT NOT NULL,
  user_id {id} NOT NULL,
  PRIMARY KEY (document_id, position)
);
CREATE INDEX received_payments_by_date ON received_payments (business_id, site_id, business_date);
--@ protect received_payments
-- A closed day keeps the list of what nobody had paid.
ALTER TABLE day_closings ADD COLUMN due_json TEXT NULL;
