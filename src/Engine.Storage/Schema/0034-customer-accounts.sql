-- Who bought it, when that is known. Older documents do not say it.
ALTER TABLE documents ADD COLUMN contact_id {id} NULL;
CREATE INDEX documents_by_contact ON documents (business_id, contact_id) WHERE contact_id IS NOT NULL;
-- How much somebody may owe. Whoever has no limit cannot buy on credit.
ALTER TABLE contacts ADD COLUMN credit_limit_paisa BIGINT NULL;
CREATE INDEX contacts_by_name ON contacts (business_id, search_text, contact_id);
-- Every copy of a slip for money that a customer paid towards the balance.
CREATE TABLE payment_slips (
  entry_id {id} NOT NULL REFERENCES customer_entries (entry_id),
  copy_number BIGINT NOT NULL,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  medium TEXT NOT NULL,
  issued_at TEXT NOT NULL,
  business_date TEXT NOT NULL,
  user_id {id} NOT NULL,
  PRIMARY KEY (entry_id, copy_number)
);
--@ protect payment_slips
--@ dated payment_slips
