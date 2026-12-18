"""LingKey Python SDK: device-bound activation, lease renewal and offline verification."""
from .client import (
    ClockSync,
    DeviceIdentity,
    LingKeyClient,
    LingKeyError,
    QilingGateClient,
    b64u_decode,
    b64u_encode,
    build_device_proof_message,
    canonical_encode,
    compute_device_key_id,
    compute_shard_hex,
    is_active_window,
    is_expired,
    normalize_license_key,
    verify_envelope_offline,
    verify_envelope_with_jwks,
)

__version__ = "0.3.1"

__all__ = [
    "ClockSync",
    "DeviceIdentity",
    "LingKeyClient",
    "LingKeyError",
    "QilingGateClient",
    "b64u_decode",
    "b64u_encode",
    "build_device_proof_message",
    "canonical_encode",
    "compute_device_key_id",
    "compute_shard_hex",
    "is_active_window",
    "is_expired",
    "normalize_license_key",
    "verify_envelope_offline",
    "verify_envelope_with_jwks",
]
