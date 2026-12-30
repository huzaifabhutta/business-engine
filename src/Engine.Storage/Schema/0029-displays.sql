-- What a device is for. All devices until now are used by people.
ALTER TABLE devices ADD COLUMN used_for TEXT NOT NULL DEFAULT 'Staff';
