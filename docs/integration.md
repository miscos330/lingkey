# Add licensing to your app

This guide uses the TypeScript SDK (`npm install lingkey`). The Python SDK (`pip install "lingkey[crypto]"`) has the same methods in snake_case. Complete programs: [`examples/node`](https://github.com/miscos330/lingkey/tree/main/examples/node), [`examples/python`](https://github.com/miscos330/lingkey/tree/main/examples/python).

## The pieces

| Term | What it is |
|---|---|
| **Product** | One app you sell, identified by its `code` (e.g. `my-app`). Sets default seats, lease length and grace period. |
| **License key** | What the customer types in. Belongs to one product; allows N devices (seats). |
| **Device identity** | An Ed25519 key pair generated on the user's machine. The server only ever sees the public half. |
| **Lease** | A signed, time-limited proof that this device may run this product. Contains `expires_at_unix` and `grace_seconds`. |
| **Refresh token** | Returned with each lease; used once to get the next lease. It rotates every time. |

## The flow

```text
first start      activate(licenseKey, device)  ──►  lease + refresh token   (uses one seat)
every start      verify lease offline with cached public keys
before expiry    renew(leaseId, refreshToken, device)  ──►  new lease + new refresh token
uninstall        deactivate(leaseId, device)  ──►  seat is free again
```

## 1. Keep one device identity per installation

```ts
import { generateDeviceIdentity, exportDeviceIdentity, importDeviceIdentity } from 'lingkey'

const device = saved ? await importDeviceIdentity(saved) : await generateDeviceIdentity()
saved = await exportDeviceIdentity(device)   // write to the app-data folder, readable only by the user
```

If you generate a new identity at every launch, each launch looks like a new machine and quickly uses up the seats. Whoever copies the saved file can act as that machine, so store it like a password (OS keychain if you can).

## 2. Activate once

```ts
const client = new LingKeyClient('https://license.example.com')
const lease = await client.activate({ productCode: 'my-app', licenseKey, clientBuild: '1.4.0', device })
// save lease (lease_id, refresh_token, envelope) next to the device identity
```

`clientBuild` lets you block old versions: turn on *require build allowlist* on the product and list accepted builds.

## 3. Verify at every start, even offline

```ts
const keys = await client.fetchJwks()            // cache these; refresh when online
const check = await LingKeyClient.verifyEnvelopeWithJwks(lease.envelope, keys)
if (!check.valid) { /* show the activation screen */ }
```

The envelope is signed by the server, so it cannot be edited to extend the date. `check.payload` contains `product_code`, `device_key_id`, `expires_at_unix`, `grace_seconds` and `offline`. Also compare `payload.device_key_id` with your stored identity so a lease copied from another machine is rejected.

## 4. Renew before it expires

```ts
const next = await client.renew({ leaseId: lease.lease_id, refreshToken: lease.refresh_token!, device })
```

A good rhythm is to renew at start-up and then when about half of the lease time has passed. If the network is down, keep running until `expires_at_unix + grace_seconds`, then ask the user to go online. Always save the new refresh token: each one works only once, and reusing an old one is rejected as `refresh_token_reused`.

## 5. Release the seat

```ts
await client.deactivate({ leaseId: lease.lease_id, device })
```

Call it from "sign out" or the uninstaller. Leases that are never renewed free their seat automatically when they expire, so a crashed machine does not hold a seat forever. Admins can also unbind a device from the console.

## Errors

The SDK throws `LingKeyError` with `code` and HTTP `status`. The ones to handle in your UI:

| `code` | Meaning | Suggested UI |
|---|---|---|
| `invalid_license_key`, `license_not_found` | Key does not exist | "Check the key and try again" |
| `seat_limit_exceeded` | All seats are in use | "Deactivate another device first" |
| `license_expired` | Subscription ended | Link to renew/buy |
| `license_suspended`, `license_revoked`, `lease_revoked` | Admin or refund action | "This license is no longer valid" |
| `lease_expired_beyond_grace`, `refresh_token_reused` | Lease can no longer be renewed | Activate again with the key |
| `rate_limit_exceeded` | Too many attempts | Retry later |

## Selling keys automatically

- **Stripe**: send `checkout.session.completed` to `POST /v2/hooks/stripe` with `metadata.product_code` (optional `duration_days`, `max_seats`). Refunds and cancelled subscriptions revoke the license named in `metadata.license_id`.
- **Any shop**: `POST /v2/hooks/provision`, see the [HTTP API](./api#provisioning-webhook).

## A word on cracking

Licensing raises the cost of piracy; it cannot make a client-side check unbreakable. LingKey makes key sharing and lease forging hard (device binding, signatures, seat limits). Keep valuable logic or content on the server, or use the encrypted content keys and signed downloads described in [Features](./features).
