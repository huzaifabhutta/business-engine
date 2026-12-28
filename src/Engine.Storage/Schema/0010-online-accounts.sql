-- These tables are only used in the cloud. Someone who may sign in over the internet.
CREATE TABLE online_accounts (
  business_id {id} NOT NULL,
  user_id {id} NOT NULL,
  site_id {id} NOT NULL,
  sign_in_name TEXT NOT NULL UNIQUE,
  password_hash TEXT NOT NULL,
  second_step_secret TEXT NOT NULL,
  last_step BIGINT NOT NULL,
  joined_at TEXT NOT NULL,
  PRIMARY KEY (business_id, user_id)
);
--@ open online_accounts
--@ sought online_accounts sign_in_name

-- A link that works once. A newer one replaces it.
CREATE TABLE online_invitations (
  business_id {id} NOT NULL,
  user_id {id} NOT NULL,
  site_id {id} NOT NULL,
  code_hash TEXT NOT NULL,
  second_step_secret TEXT NOT NULL,
  ends_at TEXT NOT NULL,
  PRIMARY KEY (business_id, user_id)
);
--@ open online_invitations
