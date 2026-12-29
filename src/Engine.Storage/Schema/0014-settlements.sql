-- Money that arrived from banks, wallets and card companies. Only used in the cloud. The program can only add rows.
CREATE TABLE settlements (
  settlement_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  method TEXT NOT NULL,
  received_on TEXT NOT NULL,
  amount_paisa BIGINT NOT NULL,
  reference TEXT NULL,
  reference_key TEXT NOT NULL,
  occurrence BIGINT NOT NULL,
  added_at TEXT NOT NULL,
  user_id {id} NOT NULL,
  user_name TEXT NOT NULL,
  UNIQUE (business_id, method, received_on, amount_paisa, reference_key, occurrence)
);
--@ protect settlements

-- What each method costs, and how long it takes. The history shows who changed it.
CREATE TABLE settlement_terms (
  business_id {id} NOT NULL,
  method TEXT NOT NULL,
  starts_on TEXT NOT NULL,
  fee_percent_ten_thousandths BIGINT NOT NULL,
  fixed_fee_paisa BIGINT NOT NULL,
  normal_days BIGINT NOT NULL,
  PRIMARY KEY (business_id, method, starts_on)
);
--@ open settlement_terms
