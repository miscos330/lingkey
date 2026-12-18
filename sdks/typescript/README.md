# lingkey (TypeScript / JavaScript SDK)

Client SDK for [LingKey 灵钥](https://github.com/miscos330/lingkey), the open-source, self-hosted software licensing server.
Zero dependencies, WebCrypto Ed25519. Works in Node.js 20+, Bun, Deno, Electron and modern browsers.

```bash
npm install lingkey
```

## Activate, renew, verify offline

```ts
import { LingKeyClient, generateDeviceIdentity, exportDeviceIdentity, importDeviceIdentity } from "lingkey";

const client = new LingKeyClient("https://license.example.com");

// 1. One key pair per installation. Persist it, or every launch counts as a new device.
const device = saved ? await importDeviceIdentity(saved) : await generateDeviceIdentity();
saved ??= await exportDeviceIdentity(device);           // store in your app's data dir (keep it private)

// 2. Activate with the customer's license key.
const lease = await client.activate({ productCode: "my-app", licenseKey: "ABCD-EFGH-...", clientBuild: "1.2.0", device });

// 3. Before the lease expires, renew it (the refresh token rotates every time).
const next = await client.renew({ leaseId: lease.lease_id, refreshToken: lease.refresh_token!, device });

// 4. Verify the signed lease offline with the server's public keys (cache them).
const keys = await client.fetchJwks();
const check = await LingKeyClient.verifyEnvelopeWithJwks(next.envelope, keys);
if (!check.valid) throw new Error(check.error);

// 5. Free the seat on uninstall / sign-out.
await client.deactivate({ leaseId: next.lease_id, device });
```

Errors are thrown as `LingKeyError` with a machine-readable `code` (for example `license_revoked`, `seat_limit_exceeded`) and the HTTP `status`.

A complete runnable example is in [`examples/node`](https://github.com/miscos330/lingkey/tree/main/examples/node).

`QilingGateClient` is still exported as a deprecated alias of `LingKeyClient`.

License: Apache-2.0
