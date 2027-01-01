-- With such a code, another computer takes the place of the one that a site had. The old one works until then.
ALTER TABLE connection_codes ADD COLUMN is_replacement BIGINT NOT NULL DEFAULT 0;
