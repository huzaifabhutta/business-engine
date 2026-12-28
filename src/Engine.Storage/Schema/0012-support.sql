-- An owner lets our support look at the business for a while. Only used in the cloud.
CREATE TABLE support_permissions (
  permission_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  user_id {id} NOT NULL,
  code_hash TEXT NOT NULL UNIQUE,
  allowed_at TEXT NOT NULL,
  ends_at TEXT NOT NULL,
  is_ended BIGINT NOT NULL
);
CREATE INDEX support_permissions_by_business ON support_permissions (business_id);
--@ open support_permissions
--@ sought support_permissions code_hash

-- Each time that someone of support opened the business. The program can only add rows.
CREATE TABLE support_visits (
  visit_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  permission_id {id} NOT NULL REFERENCES support_permissions (permission_id),
  code_hash TEXT NOT NULL,
  visitor TEXT NOT NULL,
  reason TEXT NOT NULL,
  started_at TEXT NOT NULL
);
CREATE INDEX support_visits_by_code ON support_visits (business_id, code_hash);
--@ protect support_visits
