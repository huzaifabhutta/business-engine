-- The numbers and codes for the tax authority, and whether the site makes real invoices. Each site has its own, also when the cloud manages
-- all other settings. The newest version counts, and goes before what stands in the settings.
CREATE TABLE tax_connections (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  version BIGINT NOT NULL,
  submission_json TEXT NOT NULL,
  user_id {id} NOT NULL,
  saved_at TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, version)
);
--@ protect tax_connections
