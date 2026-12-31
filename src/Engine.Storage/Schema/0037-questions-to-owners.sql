-- What the staff of a site put to the owners, who can be anywhere. The site decides what counts, and the cloud has a copy.
CREATE TABLE owner_questions (
  question_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  subject_id {id} NOT NULL,
  is_waiting BIGINT NOT NULL,
  ends_at TEXT NOT NULL,
  question_json TEXT NOT NULL
);
CREATE INDEX owner_questions_waiting ON owner_questions (business_id, site_id, ends_at) WHERE is_waiting = 1;
--@ open owner_questions
-- What an owner said. Only the cloud has it, until the site used it.
CREATE TABLE owner_answers (
  question_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  state TEXT NOT NULL,
  user_id {id} NOT NULL,
  user_name TEXT NOT NULL,
  answered_at TEXT NOT NULL
);
--@ protect owner_answers
