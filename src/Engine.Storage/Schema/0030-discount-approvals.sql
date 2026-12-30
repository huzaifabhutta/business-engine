-- Discounts above the limit that someone allowed before the payment.
CREATE TABLE discount_approvals (
  approval_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  subject_id {id} NOT NULL,
  amount_paisa BIGINT NOT NULL,
  reason TEXT NOT NULL,
  approver_id {id} NOT NULL,
  approver_name TEXT NOT NULL,
  approved_at TEXT NOT NULL
);
CREATE INDEX discount_approvals_of_subject ON discount_approvals (business_id, site_id, subject_id);
--@ protect discount_approvals
-- Who allowed an exception, if the operator could not do it alone.
ALTER TABLE exception_entries ADD COLUMN approver_id {id} NULL;
ALTER TABLE exception_entries ADD COLUMN approver_name TEXT NULL;
