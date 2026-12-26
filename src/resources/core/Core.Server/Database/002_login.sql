CREATE TABLE IF NOT EXISTS account_logins (
    account_id BIGINT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
    username VARCHAR(24) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL UNIQUE,
    salt BINARY(16) NOT NULL,
    password_hash BINARY(32) NOT NULL,
    iterations INT NOT NULL,
    failures INT NOT NULL DEFAULT 0,
    locked_until DATETIME NULL
) ENGINE=InnoDB;
ALTER TABLE characters ADD UNIQUE INDEX IF NOT EXISTS one_character (account_id);
CREATE TABLE IF NOT EXISTS admin_actions (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    actor BIGINT NULL,
    action_name VARCHAR(32) NOT NULL,
    target BIGINT NOT NULL,
    reason VARCHAR(255) NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB;
GRANT SELECT, INSERT, UPDATE(failures,locked_until) ON enhanced_core.account_logins TO 'enhanced_core'@'localhost';
GRANT SELECT, INSERT ON enhanced_core.characters TO 'enhanced_core'@'localhost';
GRANT INSERT, UPDATE(revoked_at) ON enhanced_core.bans TO 'enhanced_core'@'localhost';
GRANT INSERT ON enhanced_core.admin_actions TO 'enhanced_core'@'localhost';
