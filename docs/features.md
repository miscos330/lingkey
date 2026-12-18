# LingKey features in depth

The short version is in the [README](https://github.com/miscos330/lingkey#readme). This page lists the engineering details.


- **Zero-setup to production**: single unified binary (`QilingGate.Server`) serving Public Protocol v2 API, Admin API, interactive API docs (`/docs`), OpenAPI 3.1 (`/openapi/v1.json`), Prometheus metrics (`/metrics`), and an embedded **bilingual (`EN / 中文`)** light/dark Web Admin Console. Defaults to **SQLite WAL** and switches to **PostgreSQL 17** via one env var (`LINGKEY_STORAGE=postgres`).
- **Built-in Ed25519 signing + zero-downtime key rotation**: keys are AES-256-GCM wrapped at rest using an HKDF key derived from `LINGKEY_PEPPER`. Optional HashiCorp Vault Transit adapter is available behind `ISignerAdapter`, wrapped in an async TTL cache with a bounded negative cache for unknown `kid`s.
- **Device Proof-of-Possession (PoP)**: every lease activation, renewal, deactivation, artifact grant, content-key wrap, and offline checkout is signed by the client's Ed25519 device key against a single-use, tenant-scoped server challenge using unambiguous length-prefixed framing.
- **No silent lockups or mass kicks**:
  - Signing happens strictly **outside** database locks (never `FOR UPDATE` on `products`).
  - Crashed clients' expired seats auto-recover (`expires_at_unix > now`).
  - Atomic two-phase lease renewal protects against signer outages and provides a 15-second same-device idempotent retry window.
  - Unbinding a single device revokes only that device's sessions without bumping license-wide `session_epoch`.
  - Live database revocation checks run on every lease-scoped action so banned licenses cannot mint fresh grants during remaining lease TTL.
- **Multi-Admin RBAC & operational guardrails (`v0.2.0`)**:
  - Role hierarchy **`owner` > `operator` > `auditor`** enforced server-side with self-delete protection (`/admin/api/users`).
  - Per-IP fixed-window rate limiting on auth & public routes (`429 rate_limit_exceeded`).
  - Prometheus `GET /metrics` exporter with optional constant-time bearer token (`LINGKEY_METRICS_TOKEN`).
  - Strictly **in-memory** CSRF tokens (`HttpOnly; SameSite=Strict` cookies, zero `localStorage` usage).
- **Commerce webhooks (Generic + Native Stripe)**: issue, suspend, or revoke licenses via HMAC-SHA256 `POST /v2/hooks/provision` or native **Stripe** `POST /v2/hooks/stripe` (constant-time `Stripe-Signature` `t`/`v1` multi-key verification), plus outbound event webhooks with delivery logs in the console.
- **Encrypted content-key envelopes**: ephemeral P-256 ECDH + HKDF-SHA256 + AES-256-GCM bound to `(tenant, product, license, device_key_id, session_epoch)` AAD.
- **Tamper-evident audit chain**: fields are normalized *before* SHA-256 hashing and stored verbatim; verify end-to-end integrity in the Web console or via `GET /admin/api/audit/verify`.


## Repository Layout

```text
lingkey/
├── server/
│   ├── QilingGate.Domain/    # Pure models, Protocol v2 framing, clock policy, crypto, AuditChain
│   ├── QilingGate.Signing/   # LocalEd25519Signer, CachedSignerAdapter, optional VaultTransitSigner
│   ├── QilingGate.Storage/   # Unified IGateStore + SQLite & PostgreSQL linear migrations (001_initial.sql)
│   ├── QilingGate.Server/    # Minimal API host, /metrics, /docs, RBAC & bilingual Web Console (wwwroot/)
│   └── QilingGate.Tests/     # xUnit v3 unit + real PostgreSQL 17 integration tests
├── edge/artifact-gate/       # Optional Cloudflare Worker + R2 + 256-shard Durable Object download gate
├── sdks/
│   ├── cpp/                  # Standalone C++20 header library + Windows CNG/WinHTTP RAII + CMake
│   ├── typescript/           # Zero-dependency WebCrypto Ed25519 SDK (Node 20+ / Bun / Deno)
│   └── python/               # Clean Python 3.10+ SDK
├── scripts/                  # Live HTTP E2E smoke test script (Node 22+)
├── deploy/                   # Dockerfile, docker-compose.yml (SQLite / --profile postgres), .env.example
└── docs/                     # Protocol v2 specification and security fix ledger
```

