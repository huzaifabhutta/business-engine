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

CREATE TABLE orders (
  order_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  status TEXT NOT NULL,
  is_open BIGINT NOT NULL,
  sale_id {id} NULL REFERENCES documents (document_id),
  version BIGINT NOT NULL,
  placed_at TEXT NOT NULL,
  order_json TEXT NOT NULL
);
CREATE INDEX orders_open ON orders (business_id, site_id, placed_at) WHERE is_open = 1;
--@ open orders

CREATE TABLE cash_entries (
  entry_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  holder_id {id} NOT NULL,
  kind TEXT NOT NULL,
  amount_paisa BIGINT NOT NULL,
  reason TEXT NULL,
  document_id {id} NULL REFERENCES documents (document_id),
  order_id {id} NULL REFERENCES orders (order_id),
  occurred_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  user_id {id} NOT NULL
);
CREATE INDEX cash_entries_by_date ON cash_entries (business_id, site_id, business_date);
--@ protect cash_entries

CREATE TABLE stock_entries (
  entry_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  item_id {id} NOT NULL,
  variant_id {id} NULL,
  stock_tag TEXT NULL,
  location TEXT NOT NULL,
  change_thousandths BIGINT NOT NULL,
  kind TEXT NOT NULL,
  reason TEXT NULL,
  document_id {id} NULL REFERENCES documents (document_id),
  occurred_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  user_id {id} NOT NULL
);
CREATE INDEX stock_entries_by_item ON stock_entries (business_id, site_id, item_id);
CREATE INDEX stock_entries_by_date ON stock_entries (business_id, site_id, business_date);
--@ protect stock_entries

CREATE TABLE contacts (
  contact_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  name TEXT NOT NULL,
  phone TEXT NULL,
  search_text TEXT NOT NULL
);
--@ open contacts

CREATE TABLE customer_entries (
  entry_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  contact_id {id} NOT NULL REFERENCES contacts (contact_id),
  kind TEXT NOT NULL,
  change_paisa BIGINT NOT NULL,
  method TEXT NULL,
  reference TEXT NULL,
  document_id {id} NULL REFERENCES documents (document_id),
  occurred_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  user_id {id} NOT NULL
);
CREATE INDEX customer_entries_by_contact ON customer_entries (business_id, contact_id);
CREATE INDEX customer_entries_by_document ON customer_entries (document_id);
--@ protect customer_entries

-- The only part of a finished document that is filled in later.
CREATE TABLE document_tax (
  document_id {id} NOT NULL PRIMARY KEY REFERENCES documents (document_id),
  business_id {id} NOT NULL,
  status TEXT NOT NULL,
  tax_number TEXT NULL,
  qr_content TEXT NULL,
  message TEXT NULL,
  updated_at TEXT NOT NULL
);
--@ open document_tax

CREATE TABLE day_closings (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  business_date TEXT NOT NULL,
  closed_at TEXT NOT NULL,
  user_id {id} NOT NULL,
  PRIMARY KEY (business_id, site_id, business_date)
);
--@ protect day_closings

CREATE TABLE cash_closings (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  business_date TEXT NOT NULL,
  holder_id {id} NOT NULL,
  expected_paisa BIGINT NOT NULL,
  counted_paisa BIGINT NOT NULL,
  PRIMARY KEY (business_id, site_id, business_date, holder_id),
  FOREIGN KEY (business_id, site_id, business_date) REFERENCES day_closings (business_id, site_id, business_date)
);
--@ protect cash_closings

-- These accept nothing more for a business day that is closed.
--@ dated documents
--@ dated cash_entries
--@ dated stock_entries
--@ dated customer_entries

CREATE TABLE receipt_issues (
  document_id {id} NOT NULL REFERENCES documents (document_id),
  copy_number BIGINT NOT NULL,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  medium TEXT NOT NULL,
  issued_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  user_id {id} NOT NULL,
  PRIMARY KEY (document_id, copy_number)
);
CREATE INDEX receipt_issues_by_date ON receipt_issues (business_id, site_id, business_date);
--@ protect receipt_issues

CREATE TABLE tickets (
  ticket_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  destination TEXT NOT NULL,
  title TEXT NOT NULL,
  lines_json TEXT NOT NULL,
  state TEXT NOT NULL,
  queued_at TEXT NOT NULL,
  user_id {id} NOT NULL
);
CREATE INDEX tickets_waiting ON tickets (business_id, site_id, queued_at) WHERE state <> 'Printed';
--@ open tickets
