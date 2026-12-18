# LingKey 灵钥

[![CI](https://github.com/miscos330/lingkey/actions/workflows/ci.yml/badge.svg)](https://github.com/miscos330/lingkey/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/miscos330/lingkey)](https://github.com/miscos330/lingkey/releases)
[![License](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](./LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-512bd4.svg)](https://dotnet.microsoft.com/)

**Open-source, self-hosted software licensing for indie developers and small teams.**
License keys, device activation, offline licenses and signed downloads, on your own server, deployed with one command.

[Documentation](https://miscos330.github.io/lingkey/) · [中文说明](./README.zh-CN.md) · [Deployment guide](./docs/deploy.md) · [Features in depth](./docs/features.md) · [Protocol v2](./docs/protocol-v2.md) · [Changelog](./CHANGELOG.md)

> Formerly **QilingGate**. Existing deployments keep working: `QILING_*` settings are still read. See the [changelog](./CHANGELOG.md).

## Why LingKey

- **Your keys, your server, no per-seat fees.** Apache-2.0, a single binary or Docker image, SQLite out of the box and PostgreSQL 17 when you grow. Nothing phones home.
- **Hard to crack, easy to integrate.** Every activation is bound to an Ed25519 device key and answers a one-time server challenge, so a copied license key alone is useless. Leases, offline licenses and download grants are signed and verifiable on the client. SDKs for **C++ (Windows-ready), TypeScript and Python**.
- **From payment to key without glue code.** Native Stripe webhooks and a generic HMAC webhook issue, suspend and revoke licenses automatically, with a bilingual (EN / 中文) admin console, RBAC, audit log and Prometheus metrics.

## Quick start

On a Linux server whose domain points at it (ports 80 and 443 open):

```bash
git clone https://github.com/miscos330/lingkey.git && cd lingkey
./deploy/init.sh license.example.com      # generates deploy/.env with fresh secrets (add --postgres for PostgreSQL)
docker compose -f deploy/docker-compose.yml up -d
```

Open `https://license.example.com/` and sign in with the admin password printed by `init.sh`. HTTPS certificates, backups (`./deploy/backup.sh`) and upgrades are covered in the [deployment guide](./docs/deploy.md).

Just trying it locally (.NET 10 SDK, data is thrown away on restart):

```bash
LINGKEY_DEV_MODE=true LINGKEY_ADMIN_PASSWORD='LocalDevPassw0rd!' \
  dotnet run --project server/QilingGate.Server/QilingGate.Server.csproj
# Console http://127.0.0.1:8080/ · API docs /docs · OpenAPI /openapi/v1.json
```

Then add licensing to your app with an SDK (see [examples](./examples)):

```bash
npm install lingkey            # TypeScript / JavaScript (Node, Electron, Bun, Deno)
pip install "lingkey[crypto]"  # Python
```

Prebuilt binaries for Windows x64, Linux x64 and Linux arm64 are on the [Releases](https://github.com/miscos330/lingkey/releases) page, and the image is `ghcr.io/miscos330/lingkey` (amd64 + arm64).

## What you get

| | |
|---|---|
| **Licensing** | License keys, seat limits, expiring leases with automatic seat recovery, single-device unbind, suspend / revoke |
| **Client security** | Ed25519 device proof-of-possession, signed leases, offline `.qlic` licenses, encrypted content keys, signed download grants ([edge gate](./edge/artifact-gate)) |
| **Commerce** | Stripe webhooks (idempotent), generic HMAC provisioning webhook, outbound event webhooks with SSRF protection |
| **Operations** | Bilingual web console, owner / operator / auditor roles, tamper-evident audit chain, rate limiting, `/metrics`, health checks |
| **Deployment** | One-command Docker stack with Caddy auto-HTTPS, SQLite or PostgreSQL 17, backup and restore scripts, multi-arch images |

## How it compares

| | LingKey | Hosted licensing SaaS | Rolling your own |
|---|---|---|---|
| Cost | Free, your server | Monthly fee, often per license or seat | Your time |
| Data location | Your server | Vendor's cloud | Your server |
| Device-bound, signed activations | Built in | Varies | Usually skipped |
| Offline licenses | Built in | Varies | Hard to get right |
| Payment webhooks | Stripe + generic | Usually built in | DIY |
| Source code | Apache-2.0 | Closed or source-available | Yours |

## Ecosystem

- [qiling-storefront](https://github.com/miscos330/qiling-storefront): self-hosted storefront that sells keys through LingKey's provisioning webhook.
- [qiling-account](https://github.com/miscos330/qiling-account): customer accounts and desktop device-flow sign-in.
- [qiling-tg-support](https://github.com/miscos330/qiling-tg-support): Telegram support and FAQ bot.

## Development

```bash
dotnet test QilingGate.sln -c Release
```

Internal project and namespace names still use `QilingGate`; they will be renamed in a later release. See [CONTRIBUTING.md](./CONTRIBUTING.md), and report vulnerabilities privately as described in [SECURITY.md](./SECURITY.md).

## License

[Apache License 2.0](./LICENSE)
