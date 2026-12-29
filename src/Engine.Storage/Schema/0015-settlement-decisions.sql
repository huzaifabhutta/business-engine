-- What people decided about money received, in the order in which they did it. A new decision replaces an earlier one, but both stay.
CREATE TABLE settlement_decisions (
  business_id {id} NOT NULL,
  position BIGINT NOT NULL,
  site_id {id} NOT NULL,
  action TEXT NOT NULL,
  settlement_id {id} NOT NULL REFERENCES settlements (settlement_id),
  document_id {id} NULL,
  payment_position BIGINT NULL,
  reason TEXT NULL,
  decided_at TEXT NOT NULL,
  user_id {id} NOT NULL,
  user_name TEXT NOT NULL,
  PRIMARY KEY (business_id, position)
);
--@ protect settlement_decisions
