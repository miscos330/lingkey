# HTTP API

Every server publishes its own reference:

- Interactive docs: `https://<your-server>/docs`
- OpenAPI 3.1: `https://<your-server>/openapi/v1.json`

The SDKs wrap the client endpoints; you only call the HTTP API directly from a backend or another language.

## Client endpoints (used by the SDKs)

| Method | Path | Purpose |
|---|---|---|
| `GET` | `/v2/jwks` | Public signing keys for offline verification |
| `POST` | `/v2/challenges` | One-time challenge for a device-signed request |
| `POST` | `/v2/leases/activate` | Activate a license key on a device |
| `POST` | `/v2/leases/renew` | Exchange a refresh token for a new lease |
| `POST` | `/v2/leases/deactivate` | Release a device's seat |
| `POST` | `/v2/leases/verify-offline` | Server-side check of a lease envelope |
| `POST` | `/v2/actions/artifact-grants` | Signed download grant for a protected file |
| `POST` | `/v2/actions/content-keys` | Encrypted content key for this device |
| `POST` | `/v2/actions/offline-checkout` | Long-lived offline license |

Device-signed requests follow [Protocol v2](./protocol-v2).

## Provisioning webhook

`POST /v2/hooks/provision` lets any shop or backend issue, suspend or revoke licenses. Set `LINGKEY_PROVISION_WEBHOOK_SECRET` on the server, then sign each request:

```text
X-QG-Timestamp: <unix seconds>
X-QG-Signature: sha256=<hex HMAC-SHA256(secret, "<timestamp>.<raw JSON body>")>
```

Requests older than 5 minutes are rejected.

```json
{ "action": "issue", "product_code": "my-app", "duration_days": 365, "max_seats": 2,
  "label": "order #1001", "external_order_id": "1001" }
```

Response: `{ "license_id": "...", "license_key": "MY-...", "key_prefix": "...", "expires_at_unix": 1830000000 }`. Deliver `license_key` to the buyer; it is shown only once.

`{ "action": "revoke", "license_id": "lic_..." }` and `{ "action": "suspend", "license_id": "lic_..." }` change an existing license.

```js
import crypto from 'node:crypto'
const body = JSON.stringify({ action: 'issue', product_code: 'my-app', duration_days: 365 })
const ts = Math.floor(Date.now() / 1000)
const sig = 'sha256=' + crypto.createHmac('sha256', process.env.LINGKEY_PROVISION_WEBHOOK_SECRET).update(`${ts}.${body}`).digest('hex')
await fetch('https://license.example.com/v2/hooks/provision', {
  method: 'POST', body,
  headers: { 'content-type': 'application/json', 'x-qg-timestamp': String(ts), 'x-qg-signature': sig },
})
```

## Stripe webhook

`POST /v2/hooks/stripe`, verified with `LINGKEY_STRIPE_WEBHOOK_SECRET`. Each Stripe event id is processed once.

| Event | Effect |
|---|---|
| `checkout.session.completed` | Issues a license for `metadata.product_code` (optional `duration_days`, `max_seats`, `label`) |
| `charge.refunded`, `customer.subscription.deleted` | Revokes the license in `metadata.license_id` |

## Admin API

`/admin/api/*` powers the web console (cookie session + CSRF token, roles owner / operator / auditor). See `/docs` on your server for the full list.

## Operations

| Path | Purpose |
|---|---|
| `GET /healthz` | Health, version, storage and active signing key |
| `GET /metrics` | Prometheus metrics (bearer `LINGKEY_METRICS_TOKEN` if set) |
