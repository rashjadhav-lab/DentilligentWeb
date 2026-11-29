-- READ-ONLY. Phone data quality for mobile-number login.
-- 1. Coverage and format
SELECT COUNT(*) AS active_clients,
       SUM(Phone IS NULL OR Phone = 0)                       AS no_phone,
       SUM(CHAR_LENGTH(Phone) = 10)                          AS ten_digit,
       SUM(CHAR_LENGTH(Phone) = 12 AND Phone LIKE '91%')     AS with_91_prefix,
       SUM(Phone IS NOT NULL AND CHAR_LENGTH(Phone) NOT IN (10,12)) AS odd_length,
       SUM(Phone IS NOT NULL AND CHAR_LENGTH(Phone) = 10 AND LEFT(Phone,1) NOT IN ('6','7','8','9')) AS not_mobile
FROM ClientDetails WHERE IsActive = 1;

-- 2. Shared mobile numbers among ACTIVE clients (last 10 digits)
SELECT RIGHT(Phone, 10) AS mobile, COUNT(*) AS accounts,
       GROUP_CONCAT(ClientID ORDER BY ClientID) AS client_ids
FROM ClientDetails
WHERE IsActive = 1 AND Phone IS NOT NULL AND Phone > 0
GROUP BY RIGHT(Phone, 10) HAVING COUNT(*) > 1
ORDER BY accounts DESC LIMIT 30;

-- 3. Odd-length samples (mask if you like)
SELECT ClientID, Phone, OtherPhone FROM ClientDetails
WHERE IsActive = 1 AND Phone IS NOT NULL AND CHAR_LENGTH(Phone) NOT IN (10,12) LIMIT 20;
