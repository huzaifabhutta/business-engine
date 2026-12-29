-- Which phone or computer asked. Only a hash of a secret that it made itself, so it says nothing about the person.
ALTER TABLE order_requests ADD COLUMN sender TEXT NULL;
