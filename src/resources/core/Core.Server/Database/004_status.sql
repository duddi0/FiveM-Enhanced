CREATE TABLE IF NOT EXISTS player_needs (
    account_id BIGINT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
    hunger INT NOT NULL DEFAULT 100 CHECK(hunger BETWEEN 0 AND 100),
    thirst INT NOT NULL DEFAULT 100 CHECK(thirst BETWEEN 0 AND 100)
) ENGINE=InnoDB;
GRANT SELECT, INSERT, UPDATE ON enhanced_core.player_needs TO 'enhanced_core'@'localhost';
