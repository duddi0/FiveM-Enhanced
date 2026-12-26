CREATE TABLE IF NOT EXISTS robbery_sites (
 site VARCHAR(32) PRIMARY KEY, available_at DATETIME NOT NULL
) ENGINE=InnoDB;
INSERT IGNORE INTO robbery_sites VALUES('shop', '2000-01-01');
GRANT SELECT,UPDATE ON enhanced_core.robbery_sites TO 'enhanced_core'@'localhost';
