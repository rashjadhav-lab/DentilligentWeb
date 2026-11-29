# Dentilligent Client Portal

Client login portal: Angular frontend, ASP.NET Core (.NET 10) API, existing MySQL database.
Email OTP login, JWT in HttpOnly cookies, client and admin areas.

Status: **M1 complete** (architecture, repo skeleton, database replica, schema guard tests).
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
