# Getting started

LingKey has two halves: a **server** you run (it stores products and license keys and signs leases), and an **SDK** inside your app (it activates the key on the user's machine and checks the signed lease).

## 1. Run the server

For a quick local try (needs the [.NET 10 SDK](https://dotnet.microsoft.com/download); data is thrown away on restart):

```bash
git clone https://github.com/miscos330/lingkey.git && cd lingkey
LINGKEY_DEV_MODE=true LINGKEY_ADMIN_PASSWORD='LocalDevPassw0rd!' \
  dotnet run --project server/QilingGate.Server/QilingGate.Server.csproj
```

Open <http://127.0.0.1:8080/> and sign in as `admin`. For a real server with HTTPS, follow [Production deployment](./deploy) instead: it takes about ten minutes.

## 2. Create a product and a license key

In the console: **Products → New product** (the *code*, e.g. `my-app`, is what your app sends), then **Licenses → Issue** for that product. Or from the command line:

```bash
LINGKEY_URL=http://127.0.0.1:8080 LINGKEY_ADMIN_PASSWORD='LocalDevPassw0rd!' node scripts/demo-license.mjs my-app
# {"product_code":"my-app","license_key":"MY-XXXXX-XXXXX-XXXXX-XXXXX"}
```

## 3. Check the license from your app

```bash
npm install lingkey            # or: pip install "lingkey[crypto]"
```

```ts
import { LingKeyClient, generateDeviceIdentity } from 'lingkey'

const client = new LingKeyClient('http://127.0.0.1:8080')
const device = await generateDeviceIdentity()     // persist this, see the integration guide
const lease = await client.activate({ productCode: 'my-app', licenseKey: 'MY-XXXXX-...', device })
const check = await LingKeyClient.verifyEnvelopeWithJwks(lease.envelope, await client.fetchJwks())
console.log(check.valid ? 'licensed' : `not licensed: ${check.error}`)
```

[Add licensing to your app](./integration) explains the full flow: keeping the device key, renewing, working offline and releasing seats. Runnable versions are in [`examples/`](https://github.com/miscos330/lingkey/tree/main/examples).

## 4. Sell keys automatically

Point a Stripe webhook at `https://<your-server>/v2/hooks/stripe`, or call the generic HMAC webhook `POST /v2/hooks/provision` from your shop. See the [HTTP API](./api).
