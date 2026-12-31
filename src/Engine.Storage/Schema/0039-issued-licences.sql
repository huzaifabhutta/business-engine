-- What the online service agreed with each site about its licence, and the last one that it signed. At a site it stays empty.
CREATE TABLE issued_licences (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  paid_until TEXT NULL,
  is_stopped BIGINT NOT NULL,
  last_number BIGINT NOT NULL,
  computer_key TEXT NULL,
  issued_at TEXT NULL,
  valid_until TEXT NULL,
  PRIMARY KEY (business_id, site_id)
);
--@ open issued_licences
--@ listed issued_licences
