# Client Login Portal: Pre-M1 Assessment

Status: **awaiting approval**. No application code written yet.

## 0. Inspection findings

| Item | Finding | Impact |
|---|---|---|
| Project directory | Empty. No existing code, no git repo. | Greenfield build. Need a GitHub repo to push to (this cloud container is ephemeral). |
| Database access | No MySQL credentials or network route to your DB from this session. | Schema assessed from the DDL you supplied. Live checks are in `db/assessment/readonly_checks.sql` for you to run (SELECT/SHOW only). |
| Tooling | Node 22 and Docker present. .NET SDK not installed. | I will install the .NET SDK and run a local MySQL (Docker) with an exact replica of `ClientDetails` for tests. Production data is never touched. |
| **.NET 8 support** | .NET 8 LTS reached end of support on 10 Nov 2026. | **Recommend .NET 10 LTS** (supported to Nov 2028). Same code style. Needs your approval since the brief says .NET 8. |

## 1. Architecture proposal

```
Browser (Angular SPA)
   │  HTTPS, HttpOnly cookie + X-XSRF-TOKEN header
   ▼
Reverse proxy (Nginx/IIS)  ── serves Angular static files, TLS, forwards /api
   ▼
ASP.NET Core Web API
   ├─ Controllers   (Auth, Client, Admin)  thin, no logic
   ├─ Services      (AuthService, OtpService, EmailService, ClientService, AuditService)
   ├─ Data          (EF Core + MySQL provider, read-only mapping of ClientDetails)
   ├─ Middleware    (global exception → ProblemDetails, correlation ID, security headers)
   └─ Background    (OTP/session cleanup job, email send queue with retry)
   ▼
MySQL (existing DB)  ClientDetails (untouched)  +  new portal_* tables
   ▼
SMTP provider (OTP emails)
```

Key choices:
- **Single API, single DB.** Same-site deployment (Angular served from the same domain as `/api`) so cookies can be `SameSite=Strict` and CORS stays closed in production.
- **EF Core** with the MySQL provider. `ClientDetails` is mapped with `ExcludeFromMigrations()` so migrations can never alter it. Provider version compatibility with .NET 10 is verified in M2; if it lags, fallback is Dapper for `ClientDetails` reads plus plain SQL migration scripts.
- **Password column is not mapped at all**, so it can never be selected or serialised.
- Logging: Serilog, JSON output, with a redaction policy (no OTPs, no tokens, emails masked as `v***@gmail.com`).
- API versioning: not needed now (one first-party client). Paths stay as specified.

## 2. Database integration plan

### 2.1 `ClientDetails` (read, plus one admin write)
- Reads only, except `IsActive` updated by the admin activate/deactivate feature. **Please confirm** this write is intended, since the brief also says "do not modify existing production records". Every change is audit-logged.
- Email lookup: `WHERE LOWER(TRIM(EmailAddress)) = @normalisedEmail` (parameterised). `TEXT` cannot be fully indexed, so this is a table scan. Fine for tens of thousands of rows (milliseconds). If the table is large, an optional prefix index `(EmailAddress(191))` can be proposed later, **only with your approval**.
- `Phone` is `BIGINT`, so leading zeros are already lost. Displayed as stored.
- `SplInstruction` is `NOT NULL` with no default. Irrelevant because the portal never inserts clients.

### 2.2 Duplicate email policy (decision needed)
| Matches | Behaviour (recommended) |
|---|---|
| 0 | Generic response. No email sent. |
| 1 active | Send OTP. |
| 1 inactive | Generic UI response; email tells owner "account inactive, contact us". |
| 2+ active | **Block login**, generic UI response, security log entry, shown in admin "data issues" list for cleanup. |
| 1 active + others inactive | Log in to the single active account. |

Alternative: after OTP, let the user pick which ClientID to enter. More flexible, but riskier and more complex. I recommend blocking until data is cleaned.

### 2.3 New tables (migrations touch only these)
All InnoDB, `utf8mb4`, UTC `DATETIME(6)`.

**`ClientLoginOTP`**
| Column | Type | Notes |
|---|---|---|
| OTPID | BIGINT PK AI | |
| ClientID | INT NOT NULL | FK → ClientDetails.ClientID, ON DELETE CASCADE |
| OTPHash | BINARY(32) | HMAC-SHA256(otp, server pepper, OTPID salt) |
| CreatedAt / ExpiresAt | DATETIME(6) | expiry = +5 min |
| IsVerified / IsConsumed | TINYINT(1) | |
| AttemptCount | INT | max 5 |
| InvalidatedAt | DATETIME(6) NULL | set when a newer OTP is issued |
| RequestIp | VARBINARY(16) | for rate-limit forensics |
| Indexes | (ClientID, CreatedAt), (ExpiresAt) | |

**`ClientSession`** (enables real logout and instant revocation)
SessionID (CHAR(36) PK = JWT `jti`), ClientID FK, CreatedAt, ExpiresAt, RevokedAt, IpAddress, UserAgent(255).

**`AdminAuditLog`**
AuditID, AdminClientID, TargetClientID, Action (`ACTIVATE`/`DEACTIVATE`), OldValue, NewValue, CreatedAt, IpAddress.

Adding a foreign key does not change `ClientDetails` columns, but it does mean a client row with OTP rows is cascade-cleaned on delete. If you prefer zero coupling, I will skip the FK and enforce integrity in code. **Your call.**

## 3. API specification

All responses JSON. Errors use RFC 7807 ProblemDetails. Auth = HttpOnly cookie `__Host-cp_session` + `X-XSRF-TOKEN` header on state-changing requests.

| Method & path | Auth | Request | Success response | Notes |
|---|---|---|---|---|
| POST `/api/auth/send-otp` | Anonymous | `{ emailAddress }` | 200 `{ success, message, otpRequestId, resendAfterSeconds: 60, expiresInSeconds: 300 }` | Always the same message whether or not the email exists. Rate limit: 5/15 min per email, 20/hour per IP. |
| POST `/api/auth/resend-otp` | Anonymous | `{ otpRequestId }` | same as above | 60 s cooldown enforced server-side. Invalidates prior OTPs. |
| POST `/api/auth/verify-otp` | Anonymous | `{ otpRequestId, otp }` | 200 `{ success, message, client: { clientID, name, emailAddress, isAdmin } }` + Set-Cookie | 5 attempts per OTP, then OTP locked. Constant-time compare. |
| POST `/api/auth/logout` | Client | none | 204 | Revokes session row, clears cookie. |
| GET `/api/auth/me` | Client | none | 200 `{ clientID, name, emailAddress, isAdmin, expiresAt }` | Used by Angular on app start. |
| GET `/api/client/profile` | Client | none | 200 profile DTO (name, ID, email, phone, otherPhone, address, area, city, stateCode, scannerID, isActive) | ClientID from JWT only. |
| GET `/api/client/dashboard` | Client | none | 200 summary DTO | Same rule. |
| GET `/api/admin/clients` | Admin | `?search=&isActive=&page=1&pageSize=25` | 200 paged list | Search name / email / phone. Max pageSize 100. |
| GET `/api/admin/clients/{clientId}` | Admin | none | 200 detail DTO | No password, no internal GPS by default. |
| PUT `/api/admin/clients/{clientId}/status` | Admin | `{ isActive, reason }` | 200 updated DTO | Admin cannot deactivate self. Audit logged. Active sessions of a deactivated client are revoked. |

`otpRequestId` is an opaque random ID, so the OTP step never exposes ClientID or confirms that an email exists (a dummy ID is returned for unknown emails).

**Deviation from the brief:** the example login response includes `accessToken` in the body. With HttpOnly cookies the token should **not** be readable by JavaScript, so I will omit it from the body. Tell me if a non-browser client (mobile app, scanner software) needs a bearer token; I would add a separate endpoint for that.

## 4. Frontend page structure

Angular (latest stable), standalone components, signals, lazy-loaded routes, Angular Material or a light custom design system.

| Route | Component | Guard |
|---|---|---|
| `/login` | LoginComponent (email card) | guestGuard |
| `/login/verify` | OtpVerificationComponent (6 boxes, paste support, 60 s resend timer, 5:00 expiry countdown) | guestGuard + pending-OTP state |
| `/dashboard` | DashboardComponent | authGuard |
| `/profile` | ProfileComponent (read-only) | authGuard |
| `/admin` | AdminDashboardComponent (counts: active, inactive, data issues) | adminGuard |
| `/admin/clients` | ClientListComponent (search, filter, paging) | adminGuard |
| `/admin/clients/:id` | ClientDetailComponent (activate/deactivate with confirm dialog) | adminGuard |
| `**` | NotFoundComponent | none |

Core: `AuthService` (signal state from `/api/auth/me`), `httpInterceptor` (credentials, XSRF, 401 → logout + redirect, error toasts), `SessionTimerService` (auto-logout at expiry with 2-minute warning). Guards are UX only; the API enforces everything.

## 5. Security assessment

| Risk | Mitigation |
|---|---|
| Account enumeration | Identical response text, status and similar timing for unknown / inactive / duplicate / valid emails. Inactive notice goes by email, not UI (**conflicts with brief**, see Q3). |
| OTP brute force | 1,000,000 combinations, 5 attempts per OTP, max 5 OTPs per 15 min per email, per-IP limits. Success odds per window are about 0.0025%. |
| OTP leakage | Stored as HMAC with server-side pepper; never logged; email body only. CSPRNG (`RandomNumberGenerator.GetInt32`). |
| Token theft (XSS) | HttpOnly, Secure, `SameSite=Strict`, `__Host-` cookie. Strict CSP, no `innerHTML`. |
| CSRF | ASP.NET antiforgery with Angular's built-in XSRF header support, plus SameSite=Strict. |
| IDOR | No client endpoint accepts a ClientID. Admin endpoints require `Admin` policy. Tested explicitly. |
| Privilege drift | Each request re-checks the session row and `IsActive`/`IsAdmin` from DB (indexed PK lookups), so deactivation or demotion takes effect immediately, not at token expiry. |
| Session length | 30-minute access token, sliding renewal while active, 8-hour absolute max. Adjustable. |
| Rate limiting across servers | Built-in ASP.NET limiter is per-instance. Fine for one server; OTP counters are also enforced in the DB so limits hold even with multiple instances. |
| Secrets | Environment variables only, `.env.example` with placeholders, `.gitignore` for `.env`. JWT key min 256-bit. |
| Excess DB privileges | Recommend a dedicated MySQL user: SELECT on `ClientDetails`, UPDATE on `ClientDetails.IsActive` only, full rights on new tables only. |
| Legacy `Password` column | Never mapped or read. If it is plaintext today, that is a separate risk worth fixing in the legacy system. |
| Headers | HSTS, CSP, X-Content-Type-Options, Referrer-Policy, frame-ancestors none. |
| Email deliverability | SPF, DKIM, DMARC on the sending domain, otherwise OTPs land in spam. |

## 6. Milestone plan

| # | Scope | Exit tests |
|---|---|---|
| M1 | Repo skeleton, solution layout, Docker MySQL replica of `ClientDetails`, seed data with duplicate/inactive/admin cases, CI script | Schema-equality test passes |
| M2 | API project, config, Serilog, exception middleware, health check, EF read-only mapping | DB connection + ClientID mapping tests |
| M3 | OTP / session / audit tables via migrations, OtpService, EmailService (SMTP + dev capture sink) | OTP hash, expiry, invalidation unit tests; "ClientDetails unchanged after migration" test |
| M4 | send / resend / verify endpoints, rate limits | All auth scenarios in brief section 11 |
| M5 | JWT cookie auth, sessions, policies, logout, `/me` | All authorization scenarios incl. expired / tampered JWT |
| M6 | Angular shell, login + OTP pages | Component + e2e (Playwright) tests |
| M7 | Dashboard + profile | Unit + e2e |
| M8 | Admin dashboard, client list, status change | API + e2e, non-admin denial |
| M9 | Security pass: OWASP checklist, dependency audit, header scan, fixes | Full suite green |
| M10 | Docker images, Nginx/IIS config, README, runbook, backup/rollback notes | Clean-machine deployment test |

Each milestone ends with: work done, files changed, test output, open issues, then a stop for your approval.

## 7. Questions before M1

1. **Repo:** which GitHub repository should I push to? (Without one, work is lost when this container is reclaimed.)
2. **.NET version:** approve .NET 10 LTS instead of .NET 8 (end of support)?
3. **Inactive accounts:** generic UI message plus explanatory email (recommended), or show "account inactive" on screen as the brief says (reveals the account exists)?
4. **Duplicates:** approve "block when 2+ active accounts share an email"?
5. **Who logs in:** should every `LoginTypesID` be allowed, or only certain values (e.g. exclude delivery staff)?
6. **Admin writes:** confirm admins may change `IsActive` on production records.
7. **Foreign key:** FK with cascade on new tables, or no FK?
8. **Hosting:** Windows/IIS, Linux VM, or Docker? And which SMTP provider (Gmail Workspace, SES, SendGrid, Zoho)?
9. **Live DB check:** please run `db/assessment/readonly_checks.sql` and share the output (mask emails if you like).
