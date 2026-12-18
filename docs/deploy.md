# LingKey Production Deployment

Deploy LingKey with HTTPS on a single Linux server in about 10 minutes:

- **Caddy** obtains and renews HTTPS certificates automatically and is the only public entry point (ports 80/443).
- **LingKey** is the license gateway; it is not exposed directly.
- **Database**: SQLite by default (single host, small to medium scale), or the bundled PostgreSQL 17.

[中文版](./deploy.zh-CN.md)

## 1. Prerequisites

| Item | Requirement |
| --- | --- |
| Server | Linux, 1 vCPU / 1 GB RAM or more, public IP |
| Software | Docker 24+, Docker Compose v2.20+, `openssl`, `git` |
| Domain | A subdomain (e.g. `gate.example.com`) with an A/AAAA record pointing at the server |
| Ports | TCP 80, TCP 443 and UDP 443 open in the firewall / security group |

Install Docker if needed: `curl -fsSL https://get.docker.com | sh`

## 2. Deploy

```bash
git clone https://github.com/miscos330/lingkey.git
cd lingkey

# Generates deploy/.env with a fresh pepper, admin password and metrics token
./deploy/init.sh gate.example.com
# PostgreSQL instead of SQLite: ./deploy/init.sh gate.example.com --postgres

docker compose -f deploy/docker-compose.yml up -d
docker compose -f deploy/docker-compose.yml ps
```

`init.sh` prints the admin password once: **write it down**. After a few seconds open `https://gate.example.com/` and sign in as `admin`.

> **Back up `deploy/.env` somewhere safe.** Its `LINGKEY_PEPPER` keys the license-key hashes and encrypts the signing keys. If it is lost, every issued license key stops working and database backups become useless.

To try it locally, run `./deploy/init.sh localhost`; Caddy then uses a self-signed certificate.

## 3. First steps

1. Create a product (e.g. `my-app`) on the Products page.
2. Generate license keys on the Licenses page (keys are shown only once).
3. Integrate an SDK (C++ / TypeScript / Python, see `sdks/`) with base URL `https://gate.example.com`.
4. For payments, set `LINGKEY_STRIPE_WEBHOOK_SECRET` or `LINGKEY_PROVISION_WEBHOOK_SECRET` in `deploy/.env` and run `docker compose -f deploy/docker-compose.yml up -d` again.

## 4. Backup and restore

```bash
./deploy/backup.sh                          # writes deploy/backups/lingkey-backup-<timestamp>.tar.gz
./deploy/restore.sh deploy/backups/lingkey-backup-XXXX.tar.gz
```

- An archive contains `.env` (with the pepper), the `/data` volume (SQLite database and signing keyring, as data.tar.gz) and, with PostgreSQL, a `pg_dump`.
- The gate pauses for a few seconds during backup so the SQLite files are consistent.
- **Archives are secrets**: whoever holds one can mint valid license keys. Encrypt them and copy them off the server regularly.
- Restore refuses to run when the existing `deploy/.env` has a different pepper than the archive.

Daily backup at 03:00 with 14-day retention (`crontab -e`):

```cron
0 3 * * * cd /path/to/lingkey && ./deploy/backup.sh && find deploy/backups -name '*.tar.gz' -mtime +14 -delete
```

## 5. Upgrade

```bash
cd lingkey
./deploy/backup.sh
git pull
docker compose -f deploy/docker-compose.yml pull
docker compose -f deploy/docker-compose.yml up -d
```

The stack runs `ghcr.io/miscos330/lingkey:latest`. Pin a release with `LINGKEY_IMAGE_TAG=v0.3.1` in `deploy/.env`, or build from source with `docker compose -f deploy/docker-compose.yml up -d --build`.

### Upgrading from QilingGate 0.3.0

The project was renamed to LingKey in 0.3.1. Your `deploy/.env` keeps working as is (old `QILING_*` names are still read). Run the upgrade above with `up -d --remove-orphans` once, so the old `qiling-gate` container is replaced by `lingkey` on the same volumes. Optionally rename the settings: `sed -i 's/^QILING_/LINGKEY_/' deploy/.env`.

## 6. Behind Cloudflare (orange cloud)

1. Set SSL/TLS mode to **Full (strict)**.
2. Set `LINGKEY_CLIENT_IP_HEADER=CF-Connecting-IP` in `deploy/.env` so rate limits see visitors' real IPs.
3. **Restrict ports 80/443 to [Cloudflare's IP ranges](https://www.cloudflare.com/ips/)** in your firewall; otherwise anyone can bypass Cloudflare and forge that header.

## 7. Using your own Nginx / reverse proxy

Skip the bundled Caddy and bind the gate to localhost with `deploy/docker-compose.override.yml`:

```yaml
services:
  caddy:
    profiles: ["disabled"]
  lingkey:
    ports:
      - "127.0.0.1:8080:8080"
```

Proxy to `127.0.0.1:8080` and send `X-Forwarded-For`. The container trusts private networks by default (`LINGKEY_TRUSTED_PROXIES=private`), which covers the Docker bridge.

## 8. Troubleshooting

| Symptom | Cause and fix |
| --- | --- |
| Gate exits immediately with `refused to start` | Pepper or password missing or still a placeholder. Re-run `init.sh` or set real values. |
| Certificate errors | DNS not pointing at the server or ports 80/443 blocked. See `docker compose -f deploy/docker-compose.yml logs caddy`. |
| Everyone gets 429 | The gate sees the proxy's IP. Configure `LINGKEY_TRUSTED_PROXIES` / `LINGKEY_CLIENT_IP_HEADER` (sections 6 and 7). |
| Webhook delivery error `webhook_url_private_address` | Outbound webhooks must target public https URLs. For receivers on your own private network set `LINGKEY_WEBHOOK_ALLOW_PRIVATE_NETWORKS=true`. |
| Logs | `docker compose -f deploy/docker-compose.yml logs -f lingkey` |

## 9. Go-live checklist

- [ ] `deploy/.env` is backed up offline and has mode 600.
- [ ] You have signed in as admin and created least-privilege accounts (operator / auditor) for others.
- [ ] `backup.sh` runs on a schedule and archives are copied off-site.
- [ ] Only ports 22, 80 and 443 are reachable from the internet.
- [ ] Prometheus scrapes `/metrics` with `LINGKEY_METRICS_TOKEN`.
