# SchemaGuard

SchemaGuard is a .NET 11 application-aware database migration risk analyzer.

## What It Analyzes

- EF Core migration operations in C# migration files
- Added, removed, altered, and renamed tables, columns, indexes, and constraints
- C# property and identifier references in the target application
- Deterministic risk scores and actionable recommendations

## CLI

```bash
dotnet run --project src/SchemaGuard.Cli -- analyze \
  --migrations ./Migrations \
  --source ./src \
  --format json \
  --threshold 50
```

Exit codes:

- `0`: completed below the risk threshold
- `1`: completed at or above the risk threshold
- `2`: invalid arguments or analysis error

## API

Run the API:

```bash
dotnet run --project src/SchemaGuard.Api
```

Submit an analysis:

```bash
curl -X POST http://localhost:5000/api/analysis \
  -H "Content-Type: application/json" \
  -d '{"migrationDirectory":"./Migrations","sourceDirectory":"./src","riskThreshold":50,"format":"json"}'
```

Set `ConnectionStrings__SchemaGuard` to use PostgreSQL persistence. If it is unset, the API uses an in-memory repository.

## Quick local demo

With Docker Desktop (or another Docker Engine) running, start the demo from the repository root:

```bash
docker compose -f docker-compose.demo.yml up --build
```

Open <http://localhost:8080> and sign in with `admin` / `admin-demo`. The demo stores analysis history in memory and mounts this checkout read-only. It is for local evaluation only: it uses demo credentials, has no persistent database, and must not be exposed to the internet.

Stop it with `Ctrl+C`, then run:

```bash
docker compose -f docker-compose.demo.yml down
```

## Releases

Pushing a version tag such as `v1.0.0` runs the tests, publishes `ghcr.io/shirshendur/schemaguard:v1.0.0` for `linux/amd64` and `linux/arm64`, and creates a GitHub Release. To publish a release, first push the tag to GitHub:

```bash
git tag v1.0.0
git push origin v1.0.0
```

The production [`docker-compose.yml`](./docker-compose.yml) uses the published image. Set `SCHEMAGUARD_VERSION` to a release tag and configure the required production secrets and OIDC/database/workspace settings before starting it. The GHCR package may need to be made public in the repository's package settings, or deployment hosts must authenticate to GHCR.

## Product Landing Page and Dashboard

The public product landing page is available at `/`. The signed-in Bootstrap dashboard is available at `/Dashboard` after signing in.
It guides users through three steps: choose the migration folder, choose the application source folder, then review the risk threshold before running an analysis. The report shows whether the configured threshold was reached. The demo folders are prefilled for a first run.

Roles are issued by the configured organization identity provider:

- `Admin`: view and submit analyses, and view access guidance
- `Analyst`: view and submit analyses
- `Viewer`: view analyses and findings

Development mode provides demo accounts (`admin / admin-demo`, `analyst / analyst-demo`, `viewer / viewer-demo`). Demo authentication is disabled outside Development.

## Production Deployment

Production startup intentionally fails closed unless OIDC, PostgreSQL, a persistent data-protection key directory, and an allowed analysis workspace are configured. Users and group membership are managed in your organization’s identity provider; SchemaGuard does not store passwords or offer public registration.

1. Register SchemaGuard as an OIDC web application with your identity provider. Add `https://<your-host>/signin-oidc` as the callback URL.
2. Configure `Authentication:OpenIdConnect:Authority`, `ClientId`, and `ClientSecret` using your deployment secret manager. The authority must be HTTPS.
3. Ensure issued identity tokens contain an organization claim (`tid` by default) and a role claim (`roles` by default). Grant one or more exact SchemaGuard roles: `Admin`, `Analyst`, or `Viewer`. For IdP-specific role names, map them using `Authentication:RoleMappings:Admin`, `Analyst`, and `Viewer` arrays.
4. As a database administrator, apply [`001_create_analysis_runs.sql`](./scripts/postgres/001_create_analysis_runs.sql), then create a dedicated runtime role and grant only the needed permissions:

   ```sql
   CREATE ROLE schemaguard_app LOGIN;
   GRANT CONNECT ON DATABASE schemaguard TO schemaguard_app;
   GRANT USAGE ON SCHEMA public TO schemaguard_app;
   GRANT SELECT, INSERT ON TABLE schemaguard_analysis_runs TO schemaguard_app;
   ```

   Set its password through your database secret manager. Configure `ConnectionStrings:SchemaGuard` to use this runtime role (not the database administrator). The API no longer performs schema DDL. Set `Analysis:AllowedRoot` to an absolute workspace path and `DataProtection:KeysPath` to persistent storage shared by app replicas.
5. Add an `Analysis:Organizations` mapping for every permitted identity-provider organization claim to its own existing workspace subdirectory. Mount repositories into the matching tenant folders. Both stored analysis data and source directories are isolated by organization; paths cannot cross tenant workspaces. Symbolic links are skipped/rejected.
6. Terminate TLS at a trusted ingress/reverse proxy. Configure `ForwardedHeaders:KnownProxies` with the proxy IP addresses so OIDC callbacks and secure-cookie behavior use the external HTTPS scheme.
7. Keep database and data-protection backups, rotate OIDC credentials, and use your orchestrator’s secret store rather than committing secrets or placing them in a repository `.env` file.

The API applies organization scoping to stored runs, uses secure production cookies, rate-limits analysis submissions, sets security headers, and exposes `/health/live` and `/health/ready`. Readiness checks PostgreSQL when configured.

`docker-compose.yml` requires `SCHEMAGUARD_DB_ADMIN_PASSWORD`, `SCHEMAGUARD_CONNECTION_STRING`, `OIDC_AUTHORITY`, `OIDC_CLIENT_ID`, `OIDC_CLIENT_SECRET`, `SCHEMAGUARD_WORKSPACE_PATH`, and `SCHEMAGUARD_ORGANIZATION_ID`; do not commit their values. The Compose database account is an administrator used only for database setup; the API connection string must use the separately provisioned runtime role. Apply the SQL script and grant the runtime role before starting the API. The Compose example configures one organization workspace; add a mapping and mount for each additional organization. It is a single-node deployment example, not a substitute for managed database backups, encrypted secret distribution, TLS ingress, or high-availability operations.

## Tests

```bash
dotnet build SchemaGuard.slnx
dotnet test SchemaGuard.slnx
```
