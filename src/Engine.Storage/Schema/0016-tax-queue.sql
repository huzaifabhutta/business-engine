-- The order in which documents go to the tax authority. Where each one stands is in document_tax. The program can only add rows.
CREATE TABLE tax_submissions (
  document_id {id} NOT NULL PRIMARY KEY REFERENCES documents (document_id),
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  number BIGINT NOT NULL,
  station_code TEXT NOT NULL
);
CREATE INDEX tax_submissions_by_number ON tax_submissions (business_id, site_id, number);
--@ protect tax_submissions

-- What was sent, saved before sending, and what came back. Without a status, no answer was saved yet.
CREATE TABLE tax_exchanges (
  exchange_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  document_id {id} NOT NULL REFERENCES documents (document_id),
  registration TEXT NOT NULL,
  is_test_mode BIGINT NOT NULL,
  request TEXT NOT NULL,
  sent_at TEXT NOT NULL,
  status TEXT NULL,
  reply TEXT NULL,
  answered_at TEXT NULL
);
CREATE INDEX tax_exchanges_by_document ON tax_exchanges (document_id);
CREATE INDEX tax_exchanges_by_registration ON tax_exchanges (business_id, registration, is_test_mode);
CREATE INDEX tax_exchanges_open ON tax_exchanges (business_id, site_id) WHERE status IS NULL;
--@ open tax_exchanges
--@ kept tax_exchanges

-- Almost every document has its number or needs none, so the few others are found quickly.
CREATE INDEX document_tax_without_number ON document_tax (business_id, status) WHERE status IN ('Pending', 'Rejected', 'Uncertain');
