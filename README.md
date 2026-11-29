# Dentilligent Client Portal

Client login portal: Angular frontend, ASP.NET Core (.NET 10) API, existing MySQL database.
Email OTP login, JWT in HttpOnly cookies, client and admin areas.

Status: **M4 complete** (login APIs: send, resend, verify, account picker, rate limits). Session cookie + JWT come in M5.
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
