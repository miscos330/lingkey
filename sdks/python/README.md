# lingkey (Python SDK)

Client SDK for [LingKey 灵钥](https://github.com/miscos330/lingkey), the open-source, self-hosted software licensing server. Python 3.10+, standard library only; Ed25519 helpers use the optional `cryptography` extra.

```bash
pip install "lingkey[crypto]"
```

```python
import json, pathlib
from lingkey import DeviceIdentity, LingKeyClient, LingKeyError, verify_envelope_with_jwks

client = LingKeyClient("https://license.example.com")

# One key pair per installation. Persist it, or every launch counts as a new device.
path = pathlib.Path("device.json")
device = DeviceIdentity.from_dict(json.loads(path.read_text())) if path.exists() else DeviceIdentity.generate()
path.write_text(json.dumps(device.to_dict()))          # keep this file private

lease = client.activate("my-app", "ABCD-EFGH-...", client_build="1.2.0", device=device)
lease = client.renew(lease["lease_id"], lease["refresh_token"], device=device)

check = verify_envelope_with_jwks(lease["envelope"], client.fetch_jwks())   # works offline with cached keys
assert check["valid"], check["error"]

client.deactivate(lease["lease_id"], device=device)    # free the seat on uninstall / sign-out
```

Errors raise `LingKeyError` with a machine-readable `code` (for example `license_revoked`, `seat_limit_exceeded`) and the HTTP `status`. To keep the private key in an OS keystore or HSM, pass `raw_public_key_32=` and `sign_fn=` instead of `device=`.

A runnable example is in [`examples/python`](https://github.com/miscos330/lingkey/tree/main/examples/python). The old `qiling_gate` import and `QilingGateClient` name still work but are deprecated.

License: Apache-2.0
