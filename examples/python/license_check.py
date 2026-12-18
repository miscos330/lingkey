"""LingKey example: activate a license on this machine, verify it offline, renew it, optionally release the seat.

    pip install "lingkey[crypto]"
    LINGKEY_URL=https://license.example.com LINGKEY_PRODUCT=demo-app LINGKEY_LICENSE_KEY=XXXX-XXXX python license_check.py
    python license_check.py --deactivate      # free this machine's seat

State (device key + current lease) is kept in ./lingkey-state.json. In a real app, store it in the user's
app-data folder and keep it private: whoever has the device key can act as this machine.
"""
import json
import os
import pathlib
import sys
from datetime import datetime, timezone

from lingkey import DeviceIdentity, LingKeyClient, LingKeyError, verify_envelope_with_jwks

URL = os.environ.get("LINGKEY_URL", "http://127.0.0.1:8080")
PRODUCT = os.environ.get("LINGKEY_PRODUCT", "demo-app")
LICENSE_KEY = os.environ.get("LINGKEY_LICENSE_KEY")
APP_VERSION = "1.0.0"
STATE = pathlib.Path(os.environ.get("LINGKEY_STATE_FILE", "lingkey-state.json"))


def save(state: dict) -> None:
    STATE.write_text(json.dumps(state, indent=2))
    STATE.chmod(0o600)


def main() -> int:
    client = LingKeyClient(URL)
    state = json.loads(STATE.read_text()) if STATE.exists() else {}
    device = DeviceIdentity.from_dict(state["device"]) if "device" in state else DeviceIdentity.generate()
    state["device"] = device.to_dict()

    if "--deactivate" in sys.argv:
        if "lease" not in state:
            print("No active lease on this machine.", file=sys.stderr)
            return 1
        client.deactivate(state["lease"]["lease_id"], device=device)
        STATE.unlink()
        print("Seat released.")
        return 0

    lease = state.get("lease")
    if lease and lease.get("refresh_token"):
        lease = client.renew(lease["lease_id"], lease["refresh_token"], APP_VERSION, device=device)
        print("Renewed existing lease", lease["lease_id"])
    else:
        if not LICENSE_KEY:
            print("Set LINGKEY_LICENSE_KEY for the first activation.", file=sys.stderr)
            return 1
        lease = client.activate(PRODUCT, LICENSE_KEY, client_build=APP_VERSION, fingerprint_label="example", device=device)
        print("Activated", lease["lease_id"], "on device", device.device_key_id)
    state["lease"] = lease
    state["jwks"] = client.fetch_jwks()  # cache public keys for offline checks
    save(state)

    # What your app does at every start, even without network:
    check = verify_envelope_with_jwks(lease["envelope"], state["jwks"])
    if not check["valid"]:
        print("Lease invalid:", check["error"], file=sys.stderr)
        return 1
    expires = datetime.fromtimestamp(check["payload"]["expires_at_unix"], tz=timezone.utc).isoformat()
    print(f"LICENSE_OK product={check['payload'].get('product_code', PRODUCT)} expires={expires}")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except LingKeyError as err:
        print(f"License check failed: {err.code} (HTTP {err.status})", file=sys.stderr)
        sys.exit(1)
