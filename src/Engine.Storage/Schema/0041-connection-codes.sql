-- With this code, an owner connects the computer of a branch that was registered online. It works once. At a site it stays empty.
CREATE TABLE connection_codes (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  user_id {id} NOT NULL,
  code_hash TEXT NOT NULL UNIQUE,
  ends_at TEXT NOT NULL,
  used_key_hash TEXT NULL,
  PRIMARY KEY (business_id, site_id)
);
--@ open connection_codes
--@ sought connection_codes code_hash
