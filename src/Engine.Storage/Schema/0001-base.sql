-- Money is stored in paisa, quantity in thousandths, rates in hundredths of a percent.
-- Times are UTC text such as 2026-12-28T20:00:00.0000000Z, and business dates are 2026-12-28.

CREATE TABLE commands (
  command_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  device_id {id} NOT NULL,
  user_id {id} NOT NULL,
  type TEXT NOT NULL,
  fingerprint TEXT NOT NULL,
  result_json TEXT NOT NULL,
  completed_at TEXT NOT NULL
);
--@ protect commands

CREATE TABLE counters (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  name TEXT NOT NULL,
  value BIGINT NOT NULL,
  PRIMARY KEY (business_id, site_id, name)
);
--@ open counters

CREATE TABLE events (
  node_id {id} NOT NULL,
  sequence BIGINT NOT NULL,
  event_id {id} NOT NULL UNIQUE,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  type TEXT NOT NULL,
  version BIGINT NOT NULL,
  occurred_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  payload_json TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, node_id, sequence)
);
--@ protect events

CREATE TABLE documents (
  document_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  kind TEXT NOT NULL,
  original_document_id {id} NULL REFERENCES documents (document_id),
  order_id {id} NULL,
  operator_id {id} NOT NULL,
  invoice_number TEXT NOT NULL,
  completed_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  header_json TEXT NOT NULL,
  is_test_mode BIGINT NOT NULL,
  discount_basis TEXT NOT NULL,
  language TEXT NOT NULL,
  labels_json TEXT NOT NULL,
  discount_paisa BIGINT NOT NULL,
  net_paisa BIGINT NOT NULL,
  tax_paisa BIGINT NOT NULL,
  UNIQUE (business_id, site_id, invoice_number)
);
CREATE INDEX documents_by_date ON documents (business_id, site_id, business_date);
CREATE INDEX documents_by_time ON documents (business_id, site_id, completed_at);
CREATE INDEX documents_by_original ON documents (original_document_id);
--@ protect documents

CREATE TABLE document_lines (
  document_id {id} NOT NULL REFERENCES documents (document_id),
  position BIGINT NOT NULL,
  business_id {id} NOT NULL,
  line_id {id} NOT NULL UNIQUE,
  original_line_id {id} NULL REFERENCES document_lines (line_id),
  item_id {id} NOT NULL,
  variant_id {id} NULL,
  stock_tag TEXT NULL,
  name TEXT NOT NULL,
  quantity_thousandths BIGINT NOT NULL,
  unit_price_paisa BIGINT NOT NULL,
  price_basis TEXT NOT NULL,
  discount_paisa BIGINT NOT NULL,
  net_paisa BIGINT NOT NULL,
  tax_paisa BIGINT NOT NULL,
  tax_category TEXT NOT NULL,
  tax_rate_hundredths BIGINT NOT NULL,
  PRIMARY KEY (document_id, position)
);
CREATE INDEX document_lines_by_original ON document_lines (original_line_id);
--@ protect document_lines

CREATE TABLE document_payments (
  document_id {id} NOT NULL REFERENCES documents (document_id),
  position BIGINT NOT NULL,
  business_id {id} NOT NULL,
  method TEXT NOT NULL,
  amount_paisa BIGINT NOT NULL,
  reference TEXT NULL,
  PRIMARY KEY (document_id, position)
);
--@ protect document_payments

CREATE TABLE items (
  item_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  code TEXT NOT NULL,
  name TEXT NOT NULL,
  search_text TEXT NOT NULL,
  unit TEXT NOT NULL,
  tax_category TEXT NOT NULL,
  price_paisa BIGINT NOT NULL,
  price_basis TEXT NOT NULL,
  is_stock_tracked BIGINT NOT NULL,
  is_active BIGINT NOT NULL,
  attributes_json TEXT NOT NULL,
  UNIQUE (business_id, code)
);
--@ open items
