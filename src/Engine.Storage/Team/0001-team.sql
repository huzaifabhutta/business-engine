-- The people who sell and support the program. Only the online database has these tables, and only its owner can read them.
CREATE TABLE team_members (
  member_id {id} NOT NULL PRIMARY KEY,
  name TEXT NOT NULL,
  sign_in_name TEXT NOT NULL UNIQUE,
  role TEXT NOT NULL,
  password_hash TEXT NULL,
  second_step_secret TEXT NOT NULL,
  last_step BIGINT NOT NULL,
  invitation_hash TEXT NULL UNIQUE,
  invitation_ends_at TEXT NULL,
  wrong_count BIGINT NOT NULL,
  locked_until TEXT NULL,
  is_removed BIGINT NOT NULL,
  added_at TEXT NOT NULL
);
--@ ours team_members

CREATE TABLE team_sign_ins (
  code_hash TEXT NOT NULL PRIMARY KEY,
  member_id {id} NOT NULL REFERENCES team_members (member_id),
  started_at TEXT NOT NULL,
  ends_at TEXT NOT NULL
);
--@ ours team_sign_ins

-- Whom to call about a business.
CREATE TABLE business_contacts (
  business_id {id} NOT NULL PRIMARY KEY,
  owner_name TEXT NOT NULL,
  phone TEXT NOT NULL,
  added_at TEXT NOT NULL
);
--@ ours business_contacts

-- What a business paid for the program. A mistake is corrected by another row, with a negative amount if needed. The last one counts, so they are numbered.
CREATE TABLE licence_payments (
  payment_id {id} NOT NULL PRIMARY KEY,
  number BIGINT GENERATED ALWAYS AS IDENTITY,
  business_id {id} NOT NULL,
  amount_paisa BIGINT NOT NULL,
  way TEXT NOT NULL,
  paid_on TEXT NOT NULL,
  paid_until TEXT NOT NULL,
  note TEXT NOT NULL,
  member_id {id} NOT NULL REFERENCES team_members (member_id),
  recorded_at TEXT NOT NULL
);
CREATE INDEX licence_payments_by_business ON licence_payments (business_id, number);
--@ ours licence_payments
--@ lasting licence_payments

-- Everything that somebody of the team did. The name is kept as it was then.
CREATE TABLE team_actions (
  action_id {id} NOT NULL PRIMARY KEY,
  number BIGINT GENERATED ALWAYS AS IDENTITY,
  member_id {id} NULL,
  member_name TEXT NOT NULL,
  action TEXT NOT NULL,
  business_id {id} NULL,
  site_id {id} NULL,
  details_json TEXT NOT NULL,
  done_at TEXT NOT NULL
);
CREATE INDEX team_actions_by_number ON team_actions (number);
--@ ours team_actions
--@ lasting team_actions

-- The list of businesses has those that never connected a computer too.
--@ listed site_settings
