-- What customers see of an item besides its name. The picture is a small JPEG as Base64, because a text travels to the cloud and back like any other.
CREATE TABLE item_descriptions (
  item_id {id} NOT NULL PRIMARY KEY,
  business_id {id} NOT NULL,
  description TEXT NULL,
  picture_key TEXT NULL,
  picture TEXT NULL
);
--@ open item_descriptions
