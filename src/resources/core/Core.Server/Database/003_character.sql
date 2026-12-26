GRANT UPDATE(appearance, `position`) ON enhanced_core.characters TO 'enhanced_core'@'localhost';
CREATE TABLE IF NOT EXISTS staff_roles (
    account_id BIGINT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
    staff_role ENUM('user','mod','admin') NOT NULL
) ENGINE=InnoDB;
GRANT SELECT, INSERT, UPDATE ON enhanced_core.staff_roles TO 'enhanced_core'@'localhost';
