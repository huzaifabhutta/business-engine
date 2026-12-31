-- Who said that they bring the cash that they hold to a counter. The cash itself is in cash_entries.
CREATE TABLE cash_offers (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  user_id {id} NOT NULL,
  offered_at TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, user_id)
);
--@ open cash_offers
