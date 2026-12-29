-- The computers that a site had, one after the other. Each numbers its invoices under a code of its own, which is empty for the first.
CREATE TABLE site_nodes (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  node_id {id} NOT NULL,
  number_code TEXT NOT NULL,
  started_at TEXT NOT NULL,
  PRIMARY KEY (business_id, site_id, node_id),
  UNIQUE (business_id, site_id, number_code)
);
--@ protect site_nodes
