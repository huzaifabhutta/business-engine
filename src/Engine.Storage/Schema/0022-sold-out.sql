-- What a site cannot sell at the moment: an item, or one variant of it. A row that has ended means nothing any more.
CREATE TABLE sold_out (
  business_id {id} NOT NULL,
  site_id {id} NOT NULL,
  thing_id {id} NOT NULL,
  item_id {id} NOT NULL,
  variant_id {id} NULL,
  ends_at TEXT NULL,
  marked_at TEXT NOT NULL,
  user_id {id} NOT NULL,
  PRIMARY KEY (business_id, site_id, thing_id)
);
--@ open sold_out
