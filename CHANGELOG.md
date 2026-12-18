# Changelog

All notable changes to **LingKey** (formerly QilingGate) are documented here.

## [Unreleased]

### Added
- **SDKs ready for npm and PyPI as `lingkey`.** TypeScript: compiled ESM + type definitions, `deactivate()`, `fetchJwks()`, `verifyEnvelopeWithJwks()`, `exportDeviceIdentity()` / `importDeviceIdentity()` to persist the device key, and `LingKeyError` with the server's error `code`. Python: `DeviceIdentity`, `renew()`, `deactivate()`, `fetch_jwks()`, `verify_envelope_offline()` / `verify_envelope_with_jwks()` and `LingKeyError`.
- `publish-sdks.yml` publishes both SDKs on each GitHub Release once `NPM_TOKEN` / PyPI trusted publishing are set up.
- Runnable examples in `examples/node` and `examples/python`, exercised by CI against a live server, plus `scripts/demo-license.mjs` to create a demo license.

### Changed
- `QilingGateClient` (both SDKs) and the Python `qiling_gate` package remain as deprecated aliases.

## [0.3.1] - 2026-12-18

### Changed
- **Renamed to LingKey (灵钥).** Repository `miscos330/lingkey` (GitHub redirects the old URL), container image `ghcr.io/miscos330/lingkey`, release archives `lingkey-<tag>-<rid>`, Compose service `lingkey`. Volume names, database names and the SQLite file name are unchanged, so existing data stays attached.
- **Settings are now `LINGKEY_*`.** Every `QILING_*` variable is still read as a fallback (the new name wins when both are set), and the server logs a one-line hint when it sees old names. To migrate a Compose deployment: `sed -i 's/^QILING_/LINGKEY_/' deploy/.env`.
- `backup.sh` / `restore.sh` accept `.env` files with either prefix and old `qiling-backup-*` archives.
- README rewritten around the new positioning; the detailed feature list moved to `docs/features.md`.

### Upgrading from 0.3.0 with Docker Compose
```bash
./deploy/backup.sh
git pull                     # the updated compose file points at ghcr.io/miscos330/lingkey
docker compose -f deploy/docker-compose.yml up -d --remove-orphans
```
`--remove-orphans` removes the old `qiling-gate` container; the new `lingkey` container uses the same volumes.

## [0.3.0] - 2026-12-18

First release aimed at third-party self-hosting. See [docs/deploy.md](./docs/deploy.md).

### Security
- **Refuse to start with unsafe secrets**: outside the new `QILING_DEV_MODE`, a missing `QILING_PEPPER` or any placeholder secret from `.env.example` now stops the server (exit code 2) instead of silently generating an ephemeral pepper that made every license key unusable after a restart. `QILING_ALLOW_INSECURE_COOKIES` now defaults to `false`.
- **Webhook SSRF protection**: outbound webhooks must be `https://` to public addresses; resolved IPs are re-checked at connect time (DNS rebinding), redirects and proxies are disabled. Opt-out: `QILING_WEBHOOK_ALLOW_PRIVATE_NETWORKS=true`.
- **Real client IP behind reverse proxies**: new `QILING_TRUSTED_PROXIES` / `QILING_CLIENT_IP_HEADER`; forwarding headers are honored only from trusted peers, so per-IP rate limits work behind Nginx, Caddy, Traefik or Cloudflare without being spoofable.

### Fixed
- **Stripe webhook idempotency**: one license per Stripe event id (new `external_events` table, migration `002`); redeliveries answer `action: "duplicate"` and never re-emit a key.
- **Docker health check**: the image has no `curl`; the binary now probes itself with `--healthcheck`.

### Added
- **One-command production stack**: `deploy/init.sh`, Caddy automatic HTTPS, optional PostgreSQL 17, `deploy/backup.sh` / `deploy/restore.sh`, bilingual deployment guide, CI job exercising the stack.
- **Multi-arch container images** (`linux/amd64`, `linux/arm64`) on GHCR.
- Ordered, idempotent embedded migrations.

### Changed
- **Runtime upgraded to .NET 10 LTS** (.NET 8 reached end of support in November 2026): `net10.0` target, C# 14, `sdk:10.0` / `aspnet:10.0` container images, CI and release workflows on `10.0.x`, `Microsoft.Data.Sqlite` 10.0.16 and `Npgsql` 10.0.4.
- The service version now has a single source (`<Version>` in `Directory.Build.props`), used by `/healthz`, `/metrics`, OpenAPI and the E2E suite.
- **Breaking**: `deploy/docker-compose.yml` no longer publishes port `8080` on the host; traffic goes through Caddy on 80/443 (see the deployment guide for an override).
- **Windows C++20 SDK AV-lock resilient atomic file replace**: added `qiling_gate::win::atomic_replace_file_with_retry` in `sdks/cpp/include/qiling_gate/win_raii.hpp` with bounded backoff retries on transient Win32 `ERROR_ACCESS_DENIED`, `ERROR_SHARING_VIOLATION`, and `ERROR_LOCK_VIOLATION` locks, plus Windows selftest coverage.
- **Companion ecosystem links**: documented companion self-hosted repositories (`qiling-account`, `qiling-storefront`, `qiling-tg-support`) in `README.md`.

## [0.2.1] - 2026-12-06

### Fixed
- **PostgreSQL `SERIALIZABLE` retry (`40001`) preservation**: guard `tx.RollbackAsync()` when `NpgsqlTransaction` has already completed after a commit-time `40001` conflict so `InvalidOperationException` never masks the original `PostgresException` from `SerializableRetry` (raised retry budget to `8` attempts).
- **Concurrent PostgreSQL audit-chain appends (`23505`)**: serialize per-tenant `AppendAuditAsync` writes using `READ COMMITTED` + transaction-scoped `pg_advisory_xact_lock(7148201, hashtext(@tid))` so concurrent activations never collide on `audit_log(tenant_id, sequence)`.
- **Cross-provider `SMALLINT` status reads**: read `status` via `Convert.ToInt32(r.GetValue(i))` across SQLite and PostgreSQL.
- **CI PostgreSQL log visibility**: stream `dotnet test` output via `tee` and explicitly verify `Passed: 1` with zero skipped tests against real `postgres:17-alpine`.

## [0.2.0] - 2026-12-06

### Added
- **Multi-Admin RBAC**: `owner` > `operator` > `auditor` role hierarchy enforced across all `/admin/api/*` endpoints, plus `GET/POST/DELETE /admin/api/users` (`owner` only, self-delete blocked).
- **Per-IP Rate Limiting**: built-in ASP.NET Core fixed-window limiters (`auth` default `30/min`, `public` default `180/min`) returning `429 {"error":"rate_limit_exceeded"}`, configurable via `QILING_RATE_LIMIT_AUTH_PER_MIN` and `QILING_RATE_LIMIT_PUBLIC_PER_MIN`.
- **Prometheus Metrics**: lock-free `GateMetrics` exposed at `GET /metrics` (`text/plain; version=0.0.4`), with optional constant-time bearer guard (`QILING_METRICS_TOKEN`).
- **Built-in API Docs**: zero-CDN interactive OpenAPI explorer served at `GET /docs` alongside `/openapi/v1.json` (`0.2.0`).
- **Native Stripe Webhook Adapter**: `POST /v2/hooks/stripe` with constant-time `Stripe-Signature` (`t` / multi-`v1` secret rotation) verification and `±300s` replay guard (`checkout.session.completed`, `charge.refunded`, `customer.subscription.deleted`).
- **Upgraded Bilingual Web Admin Console (`EN / 中文`)**:
  - Live English / Simplified Chinese toggle (login & sidebar).
  - Inline Product Edit modal (`PUT /admin/api/products/{id}`).
  - License search, status filter, formula-safe CSV export, and offline `.qlic` / envelope verification panel (`POST /v2/leases/verify-offline`).
  - Outbound webhook delivery logs table (`GET /admin/api/webhooks/deliveries`).
  - Admin Users RBAC management tab (visible to `owner` role only); action controls adapt cleanly per role.
- **Real PostgreSQL 17 Integration Suite & E2E CI**:
  - `PostgresIntegrationTests` gated on `QILING_TEST_POSTGRES_DSN` running against real `postgres:17-alpine` in GitHub Actions.
  - Shared `scripts/e2e-smoke.mjs` verifying TS SDK, Python SDK, RBAC, Stripe & generic webhooks, key rotation, `/metrics`, `/docs`, audit chain, and HTTP `429` rate limit.
  - Automated Gitleaks `v8.30.1` secret-scanning job in CI.
- **Release Automation (`.github/workflows/release.yml`)**: publishes self-contained single-file binaries (`win-x64`, `linux-x64`, `linux-arm64`), `SHA256SUMS.txt`, and `ghcr.io/miscos330/qiling-gate` container images on `v*` tags.
- **Community Docs**: added `SECURITY.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, and README status badges.

## [0.1.0] - 2026-12-06

### Added
- Initial public Apache-2.0 release of **QilingGate** (`QilingGate.Domain`, `QilingGate.Signing`, `QilingGate.Storage`, `QilingGate.Server`, `QilingGate.Tests`).
- Protocol v2 device Proof-of-Possession (Ed25519) with unambiguous length-prefixed framing and single-use tenant-scoped challenges.
- Unified SQLite WAL (zero-setup default) and PostgreSQL 17 storage adapters with embedded linear SQL migrations.
- Built-in AES-256-GCM encrypted Ed25519 keyring with zero-downtime rotation, optional HashiCorp Vault Transit adapter, and async TTL/negative key caching.
- Atomic two-phase lease renewal with 15-second same-device idempotent retry grace and single-device unbind without bumping `session_epoch`.
- Live-DB-checked artifact grants, ECDH-P256 + HKDF + AES-256-GCM content-key envelopes, and offline license checkout.
- Tamper-evident length-prefixed SHA-256 audit hash chain and embedded light/dark Web Admin Console.
- Standalone C++20, TypeScript (WebCrypto), and Python 3.10+ SDKs plus optional Cloudflare Workers `edge/artifact-gate`.
