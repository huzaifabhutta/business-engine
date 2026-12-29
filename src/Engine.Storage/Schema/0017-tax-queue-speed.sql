-- The place in the queue is repeated beside the status, so that the next invoice is found at once, however many wait.
ALTER TABLE document_tax ADD COLUMN station_code TEXT NULL;
ALTER TABLE document_tax ADD COLUMN queue_number BIGINT NULL;
UPDATE document_tax SET
  station_code = (SELECT s.station_code FROM tax_submissions s WHERE s.document_id = document_tax.document_id),
  queue_number = (SELECT s.number FROM tax_submissions s WHERE s.document_id = document_tax.document_id)
WHERE document_id IN (SELECT document_id FROM tax_submissions);
DROP INDEX document_tax_without_number;
CREATE INDEX document_tax_waiting_by_station ON document_tax (business_id, station_code, queue_number) WHERE status = 'Pending';
CREATE INDEX document_tax_waiting ON document_tax (business_id, queue_number) WHERE status = 'Pending';
CREATE INDEX document_tax_undecided ON document_tax (business_id, queue_number) WHERE status IN ('Rejected', 'Uncertain');
CREATE INDEX document_tax_by_number ON document_tax (business_id, tax_number) WHERE tax_number IS NOT NULL;
