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
| 2026-11-29 | New tables get FK to ClientDetails with `ON DELETE CASCADE`. | Default, pending owner OK |
