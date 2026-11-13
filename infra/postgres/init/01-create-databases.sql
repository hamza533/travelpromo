-- Executed by the postgres image on first boot only (empty postgres_data volume).
-- The application database (POSTGRES_DB) is created by the image itself; n8n gets its own.
CREATE DATABASE n8n;
