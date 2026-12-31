-- How each person arranged a page. Without blocks it is the original page. A site and the cloud each keep their own.
CREATE TABLE page_layouts (
  business_id {id} NOT NULL,
  user_id {id} NOT NULL,
  page TEXT NOT NULL,
  blocks_json TEXT NULL,
  PRIMARY KEY (business_id, user_id, page)
);
--@ open page_layouts
