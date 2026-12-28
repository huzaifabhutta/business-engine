CREATE TABLE devices (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  device_id {id} NOT NULL,
  name TEXT NOT NULL,
  station_code TEXT NULL,
  state TEXT NOT NULL,
  key_hash TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, device_id),
  UNIQUE (business_id, site_id, station_code)
);
--@ open devices

CREATE TABLE staff_pins (
  business_id {id} NOT NULL,
  user_id {id} NOT NULL,
  pin_hash TEXT NOT NULL,
  changed_at TEXT NOT NULL,
  PRIMARY KEY (business_id, user_id)
);
--@ open staff_pins

-- The subject is a device or a person.
CREATE TABLE sign_in_locks (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  subject_id {id} NOT NULL,
  failures BIGINT NOT NULL,
  locked_until TEXT NULL,
  PRIMARY KEY (business_id, site_id, subject_id)
);
--@ open sign_in_locks

CREATE TABLE sign_ins (
  code_hash TEXT NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  user_id {id} NOT NULL,
  device_id {id} NOT NULL,
  started_at TEXT NOT NULL,
  ends_at TEXT NOT NULL,
  is_ended BIGINT NOT NULL
);
CREATE INDEX sign_ins_by_user ON sign_ins (business_id, user_id) WHERE is_ended = 0;
--@ open sign_ins
