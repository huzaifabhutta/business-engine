-- What modules add to a line, such as a note. Empty for lines without any.
ALTER TABLE document_lines ADD COLUMN attributes_json TEXT NULL;
