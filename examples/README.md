# LingKey examples

Each example does what a real app does at startup: activate the license on first run, renew the lease afterwards,
verify the signed lease offline with cached public keys, and free the seat with `--deactivate`.

| Example | SDK | Run |
|---|---|---|
| [node/](./node) | `npm install lingkey` | `node license-check.mjs` |
| [python/](./python) | `pip install "lingkey[crypto]"` | `python license_check.py` |

## Try it in two minutes

1. Start a server, locally or with the [deployment guide](../docs/deploy.md):

   ```bash
   LINGKEY_DEV_MODE=true LINGKEY_ADMIN_PASSWORD='LocalDevPassw0rd!' \
     dotnet run --project server/QilingGate.Server/QilingGate.Server.csproj
   ```

2. Create a demo product and a license key:

   ```bash
   LINGKEY_URL=http://127.0.0.1:8080 LINGKEY_ADMIN_PASSWORD='LocalDevPassw0rd!' node scripts/demo-license.mjs
   # {"product_code":"demo-app","license_key":"DEMO-XXXXX-XXXXX-XXXXX-XXXXX"}
   ```

3. Run an example with that key:

   ```bash
   cd examples/node && npm install
   LINGKEY_URL=http://127.0.0.1:8080 LINGKEY_LICENSE_KEY=DEMO-XXXXX-... node license-check.mjs
   ```

Both examples keep their state in `lingkey-state.json`. In a real app, store it in the user's app-data folder and keep it private.
