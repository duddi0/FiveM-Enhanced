CREATE TABLE IF NOT EXISTS society_funds (
 job VARCHAR(24) PRIMARY KEY,
 balance BIGINT NOT NULL DEFAULT 0 CHECK(balance>=0)
) ENGINE=InnoDB;
GRANT SELECT, INSERT, UPDATE ON enhanced_core.society_funds TO 'enhanced_core'@'localhost';
