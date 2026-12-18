"""LingKey Python 3.10+ SDK (Apache-2.0)."""
from __future__ import annotations

import base64
import hashlib
import json
import time
import urllib.error
import urllib.request
from dataclasses import dataclass
from typing import Any, Callable


def b64u_encode(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("ascii")


def b64u_decode(text: str) -> bytes:
    pad = "=" * ((4 - len(text) % 4) % 4)
    return base64.urlsafe_b64decode((text + pad).encode("ascii"))


def is_expired(expires_at_unix: int, now_unix: int) -> bool:
    """Unified expiry boundary matching Server, Edge, C++, and TypeScript SDKs."""
    return expires_at_unix <= now_unix


def is_active_window(not_before_unix: int, expires_at_unix: int, now_unix: int, max_skew: int = 60) -> bool:
    return not_before_unix <= now_unix + max_skew and not is_expired(expires_at_unix + max_skew, now_unix)


def normalize_license_key(raw: str) -> str:
    return "".join(ch.upper() for ch in raw.strip() if ch not in ("-", " ", "\t", "\r", "\n"))


def canonical_encode(fields: list[str] | tuple[str, ...]) -> bytes:
    """Length-prefixed canonical framing: '<utf8_byte_len>:<utf8_bytes>\\n'."""
    parts: list[bytes] = []
    for f in fields:
        b = (f or "").encode("utf-8")
        parts.append(f"{len(b)}:".encode("ascii") + b + b"\n")
    return b"".join(parts)


def compute_device_key_id(raw_ed25519_pub32: bytes) -> str:
    if len(raw_ed25519_pub32) != 32:
        raise ValueError("Ed25519 public key must be exactly 32 bytes.")
    return "dk_" + hashlib.sha256(raw_ed25519_pub32).hexdigest()[:24]


def compute_shard_hex(token_id: str) -> str:
    """Balanced 256-way shard hex matching Server and Edge Worker."""
    return hashlib.sha256(token_id.encode("utf-8")).hexdigest()[:2]


def build_device_proof_message(
    purpose: str,
    tenant_slug: str,
    challenge_id: str,
    nonce_b64u: str,
    device_key_id: str,
    timestamp_unix: int,
    body_sha256_hex: str,
) -> bytes:
    return canonical_encode([
        "qg-pop-v2",
        purpose,
        tenant_slug.lower(),
        challenge_id,
        nonce_b64u,
        device_key_id,
        str(timestamp_unix),
        body_sha256_hex.lower(),
    ])


@dataclass
class ClockSync:
    offset_seconds: int = 0
    synced: bool = False

    def observe(self, server_unix: int, local_unix: int | None = None) -> None:
        now = int(time.time()) if local_unix is None else local_unix
        self.offset_seconds = server_unix - now
        self.synced = True

    def now_unix(self, local_unix: int | None = None) -> int:
        now = int(time.time()) if local_unix is None else local_unix
        return now + self.offset_seconds


class LingKeyError(RuntimeError):
    """Non-2xx response. ``code`` is the server's machine-readable error, e.g. ``license_revoked``."""

    def __init__(self, code: str, status: int) -> None:
        super().__init__(f"LingKey {status}: {code}")
        self.code = code
        self.status = status


class DeviceIdentity:
    """Ed25519 device key pair (needs ``pip install lingkey[crypto]``).

    Persist it with :meth:`to_dict` / :meth:`from_dict` so the same installation keeps the same seat.
    Keep the saved form private: whoever holds it can act as this device.
    """

    def __init__(self, private_key: Any) -> None:
        from cryptography.hazmat.primitives import serialization

        self._private_key = private_key
        self.raw_public_key = private_key.public_key().public_bytes(
            serialization.Encoding.Raw, serialization.PublicFormat.Raw
        )
        self.device_key_id = compute_device_key_id(self.raw_public_key)

    @classmethod
    def generate(cls) -> "DeviceIdentity":
        from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PrivateKey

        return cls(Ed25519PrivateKey.generate())

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "DeviceIdentity":
        from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PrivateKey

        if data.get("v") != 1:
            raise ValueError("unsupported device identity format")
        return cls(Ed25519PrivateKey.from_private_bytes(b64u_decode(data["private_key"])))

    def to_dict(self) -> dict[str, Any]:
        from cryptography.hazmat.primitives import serialization

        raw = self._private_key.private_bytes(
            serialization.Encoding.Raw, serialization.PrivateFormat.Raw, serialization.NoEncryption()
        )
        return {"v": 1, "private_key": b64u_encode(raw), "public_key": b64u_encode(self.raw_public_key)}

    def sign(self, message: bytes) -> bytes:
        return self._private_key.sign(message)


def verify_envelope_offline(
    envelope: dict[str, Any],
    issuer_public_key_b64u: str,
    max_clock_skew_seconds: int = 60,
    now_unix: int | None = None,
) -> dict[str, Any]:
    """Verify a signed lease envelope without the server. Returns ``{"valid": bool, "payload"?, "error"?}``.

    Needs ``pip install lingkey[crypto]``.
    """
    from cryptography.exceptions import InvalidSignature
    from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PublicKey

    if envelope.get("algorithm") != "Ed25519":
        return {"valid": False, "error": "unsupported_algorithm"}
    signed = f"{envelope['algorithm']}.{envelope['key_id']}.{envelope['payload_base64_url']}".encode("utf-8")
    try:
        Ed25519PublicKey.from_public_bytes(b64u_decode(issuer_public_key_b64u)).verify(
            b64u_decode(envelope["signature_base64_url"]), signed
        )
    except InvalidSignature:
        return {"valid": False, "error": "invalid_signature"}
    payload = json.loads(b64u_decode(envelope["payload_base64_url"]).decode("utf-8"))
    now = int(time.time()) if now_unix is None else now_unix
    if not is_active_window(int(payload["not_before_unix"]), int(payload["expires_at_unix"]), now, max_clock_skew_seconds):
        return {"valid": False, "payload": payload, "error": "outside_active_window"}
    return {"valid": True, "payload": payload}


def verify_envelope_with_jwks(envelope: dict[str, Any], keys: list[dict[str, Any]], **kwargs: Any) -> dict[str, Any]:
    """Like :func:`verify_envelope_offline`, picking the issuer key from a JWKS list by ``key_id``."""
    key = next((k for k in keys if k.get("kid") == envelope.get("key_id")), None)
    if key is None:
        return {"valid": False, "error": "unknown_key_id"}
    return verify_envelope_offline(envelope, key["x"], **kwargs)


class LingKeyClient:
    """Protocol v2 HTTP client.

    Pass ``device=DeviceIdentity`` (simplest), or ``raw_public_key_32`` plus any Ed25519
    ``sign_fn(message: bytes) -> bytes`` (e.g. a key held in an OS keystore or HSM).
    """

    def __init__(self, base_url: str, tenant: str = "default", timeout_seconds: float = 10.0) -> None:
        self.base_url = base_url.rstrip("/")
        self.tenant = tenant.strip().lower()
        self.timeout_seconds = timeout_seconds
        self.clock = ClockSync()

    def _request(self, path: str, payload: dict[str, Any] | None = None) -> dict[str, Any]:
        req = urllib.request.Request(
            f"{self.base_url}{path}",
            data=None if payload is None else json.dumps(payload).encode("utf-8"),
            headers={"Content-Type": "application/json"},
            method="GET" if payload is None else "POST",
        )
        try:
            with urllib.request.urlopen(req, timeout=self.timeout_seconds) as resp:
                return json.loads(resp.read().decode("utf-8"))
        except urllib.error.HTTPError as exc:
            body = exc.read().decode("utf-8", errors="replace")
            try:
                code = str(json.loads(body).get("error") or f"http_{exc.code}")
            except (ValueError, AttributeError):
                code = f"http_{exc.code}"
            raise LingKeyError(code, exc.code) from exc

    def _post(self, path: str, payload: dict[str, Any]) -> dict[str, Any]:
        return self._request(path, payload)

    @staticmethod
    def _signer(
        device: DeviceIdentity | None, raw_public_key_32: bytes | None, sign_fn: Callable[[bytes], bytes] | None
    ) -> tuple[bytes, Callable[[bytes], bytes]]:
        if device is not None:
            return device.raw_public_key, device.sign
        if raw_public_key_32 is None or sign_fn is None:
            raise ValueError("pass device=DeviceIdentity, or both raw_public_key_32 and sign_fn")
        return raw_public_key_32, sign_fn

    def _signed_call(
        self,
        purpose: str,
        path: str,
        body_fields: list[str],
        payload: dict[str, Any],
        raw_pub: bytes,
        sign_fn: Callable[[bytes], bytes],
    ) -> dict[str, Any]:
        dk = compute_device_key_id(raw_pub)
        ch = self.issue_challenge(purpose, dk)
        ts = self.clock.now_unix()
        body_hash = hashlib.sha256(canonical_encode(body_fields)).hexdigest()
        msg = build_device_proof_message(purpose, self.tenant, ch["challenge_id"], ch["nonce"], dk, ts, body_hash)
        return self._post(path, {
            "tenant": self.tenant,
            **payload,
            "challenge_id": ch["challenge_id"],
            "nonce": ch["nonce"],
            "device_public_key": b64u_encode(raw_pub),
            "timestamp_unix": ts,
            "signature": b64u_encode(sign_fn(msg)),
        })

    def issue_challenge(self, purpose: str, device_key_id: str | None = None) -> dict[str, Any]:
        local_before = int(time.time())
        ch = self._post("/v2/challenges", {"tenant": self.tenant, "purpose": purpose, "device_key_id": device_key_id})
        self.clock.observe(int(ch["server_unix"]), local_before)
        return ch

    def fetch_jwks(self) -> list[dict[str, Any]]:
        """Public signing keys. Cache them to verify leases offline."""
        return self._request("/v2/jwks")["keys"]

    def activate(
        self,
        product_code: str,
        license_key: str,
        raw_public_key_32: bytes | None = None,
        sign_fn: Callable[[bytes], bytes] | None = None,
        client_build: str = "",
        fingerprint_label: str = "",
        *,
        device: DeviceIdentity | None = None,
    ) -> dict[str, Any]:
        raw_pub, sign = self._signer(device, raw_public_key_32, sign_fn)
        prod = product_code.strip().lower()
        build, fp = client_build.strip(), fingerprint_label.strip()
        return self._signed_call(
            "activate",
            "/v2/leases/activate",
            [prod, normalize_license_key(license_key), build, fp],
            {"product_code": prod, "license_key": license_key, "client_build": build, "fingerprint_label": fp},
            raw_pub,
            sign,
        )

    def renew(
        self,
        lease_id: str,
        refresh_token: str,
        client_build: str = "",
        *,
        device: DeviceIdentity | None = None,
        raw_public_key_32: bytes | None = None,
        sign_fn: Callable[[bytes], bytes] | None = None,
    ) -> dict[str, Any]:
        raw_pub, sign = self._signer(device, raw_public_key_32, sign_fn)
        lid, build = lease_id.strip(), client_build.strip()
        return self._signed_call(
            "renew",
            "/v2/leases/renew",
            [lid, refresh_token, build],
            {"lease_id": lid, "refresh_token": refresh_token, "client_build": build},
            raw_pub,
            sign,
        )

    def deactivate(
        self,
        lease_id: str,
        *,
        device: DeviceIdentity | None = None,
        raw_public_key_32: bytes | None = None,
        sign_fn: Callable[[bytes], bytes] | None = None,
    ) -> dict[str, Any]:
        """Release this device's seat (e.g. on uninstall or sign-out)."""
        raw_pub, sign = self._signer(device, raw_public_key_32, sign_fn)
        lid = lease_id.strip()
        return self._signed_call("deactivate", "/v2/leases/deactivate", [lid], {"lease_id": lid}, raw_pub, sign)


QilingGateClient = LingKeyClient
"""Deprecated alias: the project was renamed from QilingGate to LingKey."""
