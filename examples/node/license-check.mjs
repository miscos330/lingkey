// LingKey example: activate a license on this machine, verify it offline, renew it, and optionally release the seat.
//
//   npm install            # installs the "lingkey" SDK
//   LINGKEY_URL=https://license.example.com LINGKEY_PRODUCT=demo-app LINGKEY_LICENSE_KEY=XXXX-XXXX node license-check.mjs
//   node license-check.mjs --deactivate      # free this machine's seat
//
// State (device key + current lease) is kept in ./lingkey-state.json. In a real app, store it in the
// user's app-data folder and keep it private: whoever has the device key can act as this machine.
import { readFile, writeFile, rm } from 'node:fs/promises';
import {
  LingKeyClient, LingKeyError, generateDeviceIdentity, exportDeviceIdentity, importDeviceIdentity,
} from 'lingkey';

const url = process.env.LINGKEY_URL ?? 'http://127.0.0.1:8080';
const product = process.env.LINGKEY_PRODUCT ?? 'demo-app';
const licenseKey = process.env.LINGKEY_LICENSE_KEY;
const appVersion = '1.0.0';
const stateFile = process.env.LINGKEY_STATE_FILE ?? 'lingkey-state.json';

const client = new LingKeyClient(url);
const state = JSON.parse(await readFile(stateFile, 'utf8').catch(() => '{}'));
const device = state.device ? await importDeviceIdentity(state.device) : await generateDeviceIdentity();
state.device ??= await exportDeviceIdentity(device);
const save = () => writeFile(stateFile, JSON.stringify(state, null, 2), { mode: 0o600 });

try {
  if (process.argv.includes('--deactivate')) {
    if (!state.lease) throw new Error('No active lease on this machine.');
    await client.deactivate({ leaseId: state.lease.lease_id, device });
    await rm(stateFile);
    console.log('Seat released.');
    process.exit(0);
  }

  let lease = state.lease;
  if (lease?.refresh_token) {
    lease = await client.renew({ leaseId: lease.lease_id, refreshToken: lease.refresh_token, clientBuild: appVersion, device });
    console.log('Renewed existing lease', lease.lease_id);
  } else {
    if (!licenseKey) throw new Error('Set LINGKEY_LICENSE_KEY for the first activation.');
    lease = await client.activate({ productCode: product, licenseKey, clientBuild: appVersion, fingerprintLabel: 'example', device });
    console.log('Activated', lease.lease_id, 'on device', device.deviceKeyId);
  }
  state.lease = lease;
  state.jwks = await client.fetchJwks();          // cache public keys for offline checks
  await save();

  // What your app does at every start, even without network:
  const check = await LingKeyClient.verifyEnvelopeWithJwks(lease.envelope, state.jwks);
  if (!check.valid) throw new Error(`Lease invalid: ${check.error}`);
  const expires = new Date(check.payload.expires_at_unix * 1000).toISOString();
  console.log(`LICENSE_OK product=${check.payload.product_code ?? product} expires=${expires}`);
} catch (err) {
  if (err instanceof LingKeyError) console.error(`License check failed: ${err.code} (HTTP ${err.status})`);
  else console.error(err.message);
  process.exit(1);
}
