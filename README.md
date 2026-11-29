# Dentilligent Client Portal

Client login portal: Angular frontend, ASP.NET Core (.NET 10) API, existing MySQL database.
Email OTP login, JWT in HttpOnly cookies, client and admin areas.

Status: **M7 complete** (client dashboard and profile). Admin area comes in M8.
See `docs/M0-ASSESSMENT.md` and `docs/DECISIONS.md`.

## Layout
```
Backend/      ClientPortal.Api (Web API), ClientPortal.Tests (xUnit)
Frontend/     Angular app (from M6)
db/replica/   Exact copy of ClientDetails + synthetic seed, for local dev/tests only
db/assessment Read-only checks to run against production
scripts/      test.sh
docs/         assessment, decisions
```

## Local setup
Prerequisites: .NET 10 SDK, Docker, Node 22 (from M6).
```bash
cp .env.example .env        # fill in values, never commit .env
./scripts/test.sh           # starts local MySQL replica and runs all tests
```

## Safety rules
- `ClientDetails` is never altered. `ClientDetailsSchemaTests` fails if its structure changes.
- Tests only ever use the local replica database.
- No secrets in Git. Configuration comes from environment variables.

## Running the API locally
```bash
docker compose -f docker-compose.dev.yml up -d mysql
export MYSQL_HOST=127.0.0.1 MYSQL_DATABASE=clientportal_dev MYSQL_USER=portal MYSQL_PASSWORD=portal_dev_only
dotnet run --project Backend/ClientPortal.Api --no-launch-profile --urls http://127.0.0.1:5080
curl http://127.0.0.1:5080/health/ready    # "Healthy" when MySQL is reachable
```
Health endpoints: `/health/live` (process up), `/health/ready` (database reachable).

## Database migration (new tables only)
`db/migrations/001_AddClientOtpAndSession.sql` creates `ClientOTP`, `ClientSession` and `__EFMigrationsHistory`.
It never touches `ClientDetails`. Review it, then run it once on production (e.g. phpMyAdmin or `mysql < file`).
Automated tests apply this exact file to the local replica.

## Email
| `EMAIL_PROVIDER` | Use |
|---|---|
| `brevo` | Production (required). Needs `BREVO_API_KEY`, `EMAIL_FROM_ADDRESS`. Free plan: 300/day. |
| `file` | Local development. Writes `.eml` files to `./dev-mail` (git-ignored). |
| `memory` | Automated tests only. |

OTP codes and full email addresses are never written to logs.

## Login API (M4)
| Endpoint | Body | Notes |
|---|---|---|
| `POST /api/auth/send-otp` | `{ emailAddress }` | Same 200 response for registered and unknown emails. |
| `POST /api/auth/resend-otp` | `{ otpRequestId }` | 60 s cooldown, max 5 codes / 15 min per mailbox. |
| `POST /api/auth/verify-otp` | `{ otpRequestId, otp }` | Returns `client`, or `requiresAccountSelection` + `accounts` + `selectionToken` when the email is shared. |
| `POST /api/auth/select-account` | `{ selectionToken, clientId }` | Only ClientIDs inside the signed 5-minute token are accepted. |

Errors are ProblemDetails with a `code`: `OTP_INVALID`, `OTP_EXPIRED`, `OTP_LOCKED`, `OTP_THROTTLED`, `RATE_LIMITED`, `SELECTION_INVALID`.
Per-IP limits: `RATE_LIMIT_OTP_ISSUE_PER_HOUR` (20), `RATE_LIMIT_OTP_VERIFY_PER_15MIN` (30).
Set `DATA_PROTECTION_KEYS_DIR` in production so signing keys survive restarts.

## Sessions and security (M5)
- After a correct code, the API sets an **HttpOnly, SameSite=Strict** cookie (`__Host-cp_session` over HTTPS) holding a signed JWT
  (`sub` = ClientID, `role` = Admin/Client, `jti` = session ID). The token is never in a response body or readable by JavaScript.
- Every request re-checks the `ClientSession` row and reloads the client, so logout and role changes apply immediately.
- Token lifetime 30 min, renewed while active; hard limit 8 h (`JWT_LIFETIME_MINUTES`, `SESSION_ABSOLUTE_HOURS`).
- CSRF: call `GET /api/auth/csrf` first; send the `XSRF-TOKEN` cookie value in `X-XSRF-TOKEN` on every POST/PUT (Angular does this).
- Every endpoint requires login unless explicitly anonymous. Admin endpoints require `IsAdmin = 1`.
- No endpoint accepts a ClientID for the caller's own data; it always comes from the token.

| Endpoint | Access |
|---|---|
| `GET /api/auth/csrf` | anyone |
| `GET /api/auth/me` | logged in |
| `POST /api/auth/logout` | logged in |
| `GET /api/client/profile` | logged in (own record only) |
| `GET /api/client/dashboard` | logged in (own record + last sign-in) |
| `GET /api/admin/clients/{id}` | admin only |

## Frontend (Angular 22)
```bash
cd Frontend
npm ci
npm start            # http://localhost:4200, proxies /api to the API on :5080
npm run test:ci      # unit tests (Vitest)
```
Pages: `/login`, `/login/verify`, `/login/select-account`, `/dashboard`, `/profile`.
The session lives only in the HttpOnly cookie; nothing is stored in localStorage. A login in progress keeps only
its request ID and a masked email in sessionStorage.

### End-to-end tests (real browser)
Start the API with `ASPNETCORE_ENVIRONMENT=Development EMAIL_PROVIDER=file EMAIL_FILE_DIR=/tmp/mail` on :5080 and
`npm start` in `Frontend`, then:
```bash
MAIL_DIR=/tmp/mail npm run e2e
```
