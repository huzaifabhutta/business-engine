-- The licence of this computer. It is signed, so nobody can write one here. The time is the latest that the computer has seen with it.
CREATE TABLE site_licence (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  licence_text TEXT NOT NULL,
  seen_at TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id)
);
--@ open site_licence
