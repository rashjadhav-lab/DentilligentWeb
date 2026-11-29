# Production database analysis (2026-11-29)

Source: owner ran `db/assessment/readonly_checks.sql` on production (MySQL 8.4.8, Percona).

## Key findings

| # | Finding | Impact | Action |
|---|---|---|---|
| 1 | **1,569 of 1,916 clients have a blank EmailAddress**, all of them active. Only ~340 have a usable email (7 more are malformed). | Email-OTP alone locks out ~82% of active clients. | **Owner decision needed**: second login channel (phone/WhatsApp OTP) or collect emails first. |
| 2 | Real duplicates with 2+ active accounts: **one email** (ClientIDs 49, 187). One more email has 1 active + 1 inactive (586, 699). 12 others are all-inactive duplicates. | Account picker almost never shown. Inactive duplicates are ignored. | Keep picker. Optionally merge 49/187. |
| 3 | **17 accounts have IsAdmin = 1** (LoginTypesID 1, 2 and 4). | Each would get full client-management power in the portal. | Owner to review the list before M8. |
| 4 | **IsContinue = 0** on 5 active accounts. | Meaning unknown (discontinued?). | Owner to say whether it should block login. |
| 5 | Existing **`OtpDetail` table (281 rows)** and `whatsapp_log`. | Another app already does OTP, probably by phone. | Do not touch. Portal uses its own `ClientLoginOTP` table. Inspect `OtpDetail` structure (read-only) to align. |
| 6 | Tables prefixed `1` (`1ClientDetails`, `1Orders`...) look like old copies. | None. | Ignore. |
| 7 | `LoginTypes` lookup table exists (4 rows). | Can label roles later. | Read-only use in a later milestone. |
| 8 | No foreign keys reference ClientDetails. | Confirms no FK plan. | Already decided. |
| 9 | Server time_zone = SYSTEM. | Timestamps could drift with server TZ. | Portal stores all times in UTC explicitly. |
| 10 | DB user `odscadcam` has **ALL PRIVILEGES** on the whole database (Orders, Invoice, etc.). | A portal bug or breach could alter orders and invoices. | Create a dedicated least-privilege user (below). |

## Recommended portal DB user (run by owner, once)

Column-level grants: the portal can never read `Password` and can never write to ClientDetails.

```sql
CREATE USER 'portal_app'@'%' IDENTIFIED BY '<strong-password>';
GRANT SELECT (ClientID, Name, Phone, Address, EmailAddress, IsAdmin, IsActive, StateCode,
              City, ScannerID, OtherPhone, LoginTypesID, Area, IsContinue)
      ON odscadcam.ClientDetails TO 'portal_app'@'%';
-- portal-owned tables (created by migrations in M3):
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX
      ON odscadcam.ClientOTP TO 'portal_app'@'%';
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX
      ON odscadcam.ClientSession TO 'portal_app'@'%';
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER
      ON odscadcam.__EFMigrationsHistory TO 'portal_app'@'%';
```

## Follow-up read-only queries

```sql
-- Can phone be the login channel for clients without email?
SELECT SUM(TRIM(EmailAddress) = '') AS no_email,
       SUM(TRIM(EmailAddress) = '' AND Phone IS NOT NULL AND Phone > 999999999) AS no_email_but_phone
FROM ClientDetails WHERE IsActive = 1;

SHOW CREATE TABLE OtpDetail;
SELECT * FROM LoginTypes;
SELECT ClientID, Name, LoginTypesID, IsContinue FROM ClientDetails WHERE IsAdmin = 1;
```

## Phone data (active clients, 2026-11-29)

| Metric | Count |
|---|---|
| Active clients | 1,677 |
| Valid 10-digit mobile (starts 6-9) | ~1,534 (1,562 ten-digit minus 28 landline-style) |
| Stored with 91 prefix | 6 (handled by last-10-digit match) |
| No phone / zero | 44 |
| Junk or landline (`1`, `123`, `1234`, 8-digit, 11-digit) | ~109 |
| **Can log in by SMS OTP** | **~1,540 (92%)** |
| **Cannot until number fixed** | **~135 (8%)** |

Shared mobiles: largest groups are 16 accounts (9418…309) and 12 accounts (9664…697), likely clinic chains or one coordinator. Account picker shows Name, City and ClientID; must handle 16+ entries cleanly (scrollable list with search).

Rules derived:
- Input must be a valid Indian mobile: 10 digits starting 6-9 (optional +91/91/0 prefix stripped). Rejects `1`, `123`, landlines before any lookup.
- Junk stored numbers can never match valid input, so those accounts are effectively excluded with no extra code.
- Fix list for staff (run read-only, correct in the existing admin system):
  `SELECT ClientID, Name, Phone, OtherPhone FROM ClientDetails WHERE Phone IS NULL OR RIGHT(Phone,10) NOT REGEXP '^[6-9][0-9]{9}$';`
