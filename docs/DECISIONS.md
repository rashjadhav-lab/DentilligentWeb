# Decisions log

| Date | Decision | Source |
|---|---|---|
| 2026-11-29 | Backend on **.NET 10 LTS** (not .NET 8, which left support on 10 Nov 2026). | Owner approved |
| 2026-11-29 | Inactive accounts: **generic UI message only**, no extra notice email. Account existence is never revealed. | Owner |
| 2026-11-29 | Duplicate emails: **do not block**. After a correct OTP, if 2+ active accounts share the email, the user picks which account to enter. OTP proves ownership of the mailbox, so all listed accounts belong to that mailbox. | Owner ("no" to blocking) |
| 2026-11-29 | `LoginTypesID` ignored for now. Any active client may log in. Revisit later. | Owner |
| 2026-11-29 | Hosting: **Hostinger VPS** (KVM, Ubuntu) with Docker + Nginx. Hostinger shared/web hosting cannot run ASP.NET Core. | Owner chose Hostinger |
| 2026-11-29 | SMTP: **Brevo** transactional relay (free 300 emails/day, SPF/DKIM setup). Swappable via env vars. | Recommended, pending owner OK |
| 2026-11-29 | Admin activate/deactivate writes `ClientDetails.IsActive` (feature in brief), every change audit-logged. | Assumed from brief, pending owner OK |
| 2026-11-29 | Production ClientDetails is **MyISAM, utf8mb3_general_ci, ~1,916 rows**. MyISAM cannot take foreign keys or transactions, so new InnoDB tables reference ClientID **without FK**; integrity enforced in code. Email match is already case-insensitive via collation; TRIM still applied. Table scan on 1.9k rows is negligible, no index needed. | Live DB check |
| 2026-11-29 | **Login by mobile number, not email.** Client enters `ClientDetails.Phone`; OTP sent to that number. EmailAddress not used for login. | Owner |
| 2026-11-29 | OTP table named **`ClientOTP`** (new). Existing `OtpDetail` and `whatsapp_log` are never read or written. | Owner |
| 2026-11-29 | No extra checks on IsAdmin count or IsContinue. Login requires only: phone match + IsActive = 1. | Owner |
| 2026-11-29 | Phone match normalisation: digits only, last 10 digits compared (handles stored `91XXXXXXXXXX` vs `XXXXXXXXXX`). Multiple active matches → account picker after OTP. | Default, pending phone data check |
| 2026-11-29 | **IsActive check removed.** Login requires only a matching mobile number (last 10 digits of `Phone`) + correct OTP. Inactive clients (239 in production) can log in. Supersedes the IsActive rows above. | Owner |
| 2026-11-29 | **Admin activate/deactivate dropped** from M8. `PUT /api/admin/clients/{id}/status` and `AdminAuditLog` removed from scope. Portal is now **strictly read-only on ClientDetails**. | Owner |
| 2026-11-29 | SMS: build a provider-agnostic `ISmsSender`. Dev/test uses a free local sink (no real SMS). Production provider chosen before go-live (M10); no fully free option exists at production volume in India. Firebase free tier (10 SMS/day) too small. | Owner asked for free |
| 2026-11-29 | **FINAL: Email OTP only.** Supersedes mobile-number and SMS rows above. Login = `TRIM(EmailAddress)` match (case-insensitive via utf8mb3_general_ci) + correct OTP. No IsActive check. Multiple matches → account picker after OTP. Blank/invalid stored emails are left for the owner to correct; no special handling. | Owner |
| 2026-11-29 | Email delivery: **Brevo free plan (300 emails/day)** via SMTP. Dev/test uses a local mail sink. | Owner asked for free |
