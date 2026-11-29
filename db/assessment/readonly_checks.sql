-- =====================================================================
-- Client Portal: READ-ONLY database assessment
-- Safe to run on production: SELECT / SHOW only. No writes, no DDL.
-- Run with a read-only user and send the output back (mask emails if you prefer).
-- =====================================================================

-- 1. Engine, collation, row count (FK needs InnoDB; collation affects email matching)
SELECT TABLE_NAME, ENGINE, TABLE_COLLATION, TABLE_ROWS
FROM information_schema.TABLES
WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ClientDetails';

SHOW CREATE TABLE ClientDetails;
SHOW INDEX FROM ClientDetails;
SELECT VERSION() AS mysql_version, @@sql_mode AS sql_mode, @@time_zone AS tz;

-- 2. Exact duplicate emails (after trim + lowercase normalisation)
SELECT LOWER(TRIM(EmailAddress)) AS email_norm,
       COUNT(*)                  AS accounts,
       SUM(IsActive = 1)         AS active_accounts,
       GROUP_CONCAT(ClientID ORDER BY ClientID) AS client_ids
FROM ClientDetails
GROUP BY LOWER(TRIM(EmailAddress))
HAVING COUNT(*) > 1
ORDER BY active_accounts DESC, accounts DESC;

-- 3. Summary of duplicates that would actually block login (more than one ACTIVE account)
SELECT COUNT(*) AS emails_with_multiple_active_accounts
FROM (
  SELECT LOWER(TRIM(EmailAddress)) e
  FROM ClientDetails WHERE IsActive = 1
  GROUP BY e HAVING COUNT(*) > 1
) d;

-- 4. Data quality of EmailAddress
SELECT
  SUM(EmailAddress IS NULL OR TRIM(EmailAddress) = '')            AS blank_emails,
  SUM(EmailAddress <> TRIM(EmailAddress))                          AS emails_with_spaces,
  SUM(EmailAddress NOT REGEXP '^[^@[:space:]]+@[^@[:space:]]+\\.[^@[:space:]]+$') AS invalid_format,
  SUM(EmailAddress LIKE '%,%' OR EmailAddress LIKE '%;%')          AS multiple_emails_in_one_field,
  MAX(CHAR_LENGTH(EmailAddress))                                   AS max_length
FROM ClientDetails;

-- 5. Account flags distribution (who is admin / active / which login types exist)
SELECT IsAdmin, IsActive, IsContinue, LoginTypesID, COUNT(*) AS n
FROM ClientDetails
GROUP BY IsAdmin, IsActive, IsContinue, LoginTypesID
ORDER BY n DESC;

-- 6. Is there a lookup table for LoginTypesID / DeliveryBoyID / ScannerID?
SELECT TABLE_NAME, TABLE_ROWS
FROM information_schema.TABLES
WHERE TABLE_SCHEMA = DATABASE()
ORDER BY TABLE_NAME;

-- 7. Existing foreign keys pointing at ClientDetails (other apps depending on it)
SELECT TABLE_NAME, CONSTRAINT_NAME, COLUMN_NAME
FROM information_schema.KEY_COLUMN_USAGE
WHERE TABLE_SCHEMA = DATABASE() AND REFERENCED_TABLE_NAME = 'ClientDetails';

-- 8. Privileges of the account the portal will use (should be minimal)
SHOW GRANTS FOR CURRENT_USER();
