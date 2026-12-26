CREATE TABLE IF NOT EXISTS gameplay (
 account_id BIGINT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
 state_json JSON NOT NULL
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS gameplay_events (
 account_id BIGINT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
 request_id CHAR(32) CHARACTER SET ascii NOT NULL,
 kind VARCHAR(48) NOT NULL,
 counterpart BIGINT NULL,
 cash_delta BIGINT NOT NULL, bank_delta BIGINT NOT NULL,
 cash_after BIGINT NOT NULL, bank_after BIGINT NOT NULL,
 occurred_at DATETIME(6) DEFAULT CURRENT_TIMESTAMP(6),
 PRIMARY KEY(account_id,request_id),
 INDEX history(account_id,occurred_at)
) ENGINE=InnoDB;
GRANT SELECT, INSERT, UPDATE ON enhanced_core.gameplay TO 'enhanced_core'@'localhost';
GRANT SELECT, INSERT ON enhanced_core.gameplay_events TO 'enhanced_core'@'localhost';
