-- A phone asks every few seconds what became of its orders.
CREATE INDEX order_requests_of_sender ON order_requests (business_id, site_id, sender, requested_at);
