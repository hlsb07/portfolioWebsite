-- Run once as PostgreSQL administrator, through psql; never store real passwords here.
-- psql reads passwords from environment variables, quoted as SQL literals.
\getenv app_password APP_DB_PASSWORD
\getenv migrator_password MIGRATOR_DB_PASSWORD
CREATE ROLE portfolio_app LOGIN PASSWORD :'app_password';
CREATE ROLE portfolio_migrator LOGIN PASSWORD :'migrator_password';
CREATE SCHEMA portfolio_v2 AUTHORIZATION portfolio_migrator;
GRANT CONNECT ON DATABASE portfolio_analytics TO portfolio_app, portfolio_migrator;
GRANT USAGE ON SCHEMA portfolio_v2 TO portfolio_app;
ALTER DEFAULT PRIVILEGES FOR ROLE portfolio_migrator IN SCHEMA portfolio_v2
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO portfolio_app;
ALTER DEFAULT PRIVILEGES FOR ROLE portfolio_migrator IN SCHEMA portfolio_v2
    GRANT USAGE, SELECT ON SEQUENCES TO portfolio_app;
-- Existing legacy tables are intentionally not granted to portfolio_app.
