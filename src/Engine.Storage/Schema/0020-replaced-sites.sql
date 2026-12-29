-- The keys of the computers that were replaced, so that the cloud can tell them why it refuses them. At a site it stays empty.
ALTER TABLE sync_sites ADD COLUMN replaced_keys TEXT NULL;
