// LingKey TypeScript SDK (zero dependencies, WebCrypto Ed25519, Apache-2.0)

export interface SignedEnvelope {
  algorithm: string;
  key_id: string;
  payload_base64_url: string;
  signature_base64_url: string;
}

export interface LeaseResponse {
  lease_id: string;
  device_key_id: string;
  envelope: SignedEnvelope;
  refresh_token: string | null;
  idempotent_replay: boolean;
  server_unix: number;
}

const enc = new TextEncoder();
const dec = new TextDecoder();

export function base64UrlEncode(bytes: Uint8Array): string {
  let bin = "";
  for (let i = 0; i < bytes.length; i++) bin += String.fromCharCode(bytes[i]);
  return btoa(bin).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

export function base64UrlDecode(text: string): Uint8Array<ArrayBuffer> {
  const pad = text.length % 4 === 0 ? "" : "=".repeat(4 - (text.length % 4));
  const bin = atob(text.replace(/-/g, "+").replace(/_/g, "/") + pad);
  const out = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i);
  return out;
}

export function hexEncode(bytes: Uint8Array): string {
  return Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
}

/** Unified expiry rule matching Server, Edge, C++, and Python SDKs. */
export function isExpired(expiresAtUnix: number, nowUnix: number): boolean {
  return expiresAtUnix <= nowUnix;
}

export function normalizeLicenseKey(raw: string): string {
  return raw.trim().replace(/[-\s]/g, "").toUpperCase();
}

/** Unambiguous length-prefixed framing: "<utf8ByteLen>:<utf8Bytes>\n". */
export function canonicalEncode(fields: string[]): Uint8Array<ArrayBuffer> {
  const parts = fields.map((f) => {
    const body = enc.encode(f);
    const hdr = enc.encode(`${body.byteLength}:`);
    const buf = new Uint8Array(hdr.byteLength + body.byteLength + 1);
    buf.set(hdr, 0);
    buf.set(body, hdr.byteLength);
    buf[buf.byteLength - 1] = 0x0a;
    return buf;
  });
  const total = parts.reduce((acc, p) => acc + p.byteLength, 0);
  const merged = new Uint8Array(total);
  let off = 0;
  for (const p of parts) { merged.set(p, off); off += p.byteLength; }
  return merged;
}

async function sha256Hex(bytes: Uint8Array<ArrayBuffer>): Promise<string> {
  const d = await crypto.subtle.digest("SHA-256", bytes);
  return hexEncode(new Uint8Array(d));
}

/** An Ed25519 device key pair. Persist it (see exportDeviceIdentity) so the same machine keeps the same seat. */
export interface DeviceIdentity {
  keyPair: CryptoKeyPair;
  publicKeyBase64Url: string;
  deviceKeyId: string;
}

/** JSON-safe form of a DeviceIdentity. Keep it private: whoever holds it can act as this device. */
export interface SerializedDeviceIdentity {
  v: 1;
  private_key_pkcs8: string;
  public_key: string;
}

export async function computeDeviceKeyId(rawPublicKey: Uint8Array<ArrayBuffer>): Promise<string> {
  const digest = new Uint8Array(await crypto.subtle.digest("SHA-256", rawPublicKey));
  return "dk_" + hexEncode(digest.slice(0, 12));
}

export async function generateDeviceIdentity(): Promise<DeviceIdentity> {
  const keyPair = (await crypto.subtle.generateKey({ name: "Ed25519" }, true, ["sign", "verify"])) as CryptoKeyPair;
  const rawPub = new Uint8Array(await crypto.subtle.exportKey("raw", keyPair.publicKey));
  return { keyPair, publicKeyBase64Url: base64UrlEncode(rawPub), deviceKeyId: await computeDeviceKeyId(rawPub) };
}

export async function exportDeviceIdentity(device: DeviceIdentity): Promise<SerializedDeviceIdentity> {
  const pkcs8 = new Uint8Array(await crypto.subtle.exportKey("pkcs8", device.keyPair.privateKey));
  return { v: 1, private_key_pkcs8: base64UrlEncode(pkcs8), public_key: device.publicKeyBase64Url };
}

export async function importDeviceIdentity(saved: SerializedDeviceIdentity): Promise<DeviceIdentity> {
  if (saved?.v !== 1) throw new Error("unsupported device identity format");
  const rawPub = base64UrlDecode(saved.public_key);
  const privateKey = await crypto.subtle.importKey("pkcs8", base64UrlDecode(saved.private_key_pkcs8), { name: "Ed25519" }, true, ["sign"]);
  const publicKey = await crypto.subtle.importKey("raw", rawPub, { name: "Ed25519" }, true, ["verify"]);
  return { keyPair: { privateKey, publicKey }, publicKeyBase64Url: saved.public_key, deviceKeyId: await computeDeviceKeyId(rawPub) };
}

/** Thrown for non-2xx responses; `code` is the server's machine-readable error (e.g. "license_revoked"). */
export class LingKeyError extends Error {
  readonly code: string;
  readonly status: number;
  constructor(code: string, status: number) {
    super(`LingKey ${status}: ${code}`);
    this.name = "LingKeyError";
    this.code = code;
    this.status = status;
  }
}

export interface Jwk { kty: string; crv: string; kid: string; x: string; [k: string]: unknown }

export class LingKeyClient {
  private readonly baseUrl: string;
  private readonly tenant: string;
  private clockOffsetSeconds = 0;

  constructor(baseUrl: string, tenant = "default") {
    this.baseUrl = baseUrl.replace(/\/+$/, "");
    this.tenant = tenant.trim().toLowerCase();
  }

  get serverClockOffsetSeconds(): number {
    return this.clockOffsetSeconds;
  }

  private syncedUnixNow(): number {
    return Math.floor(Date.now() / 1000) + this.clockOffsetSeconds;
  }

  private async postJson<T>(path: string, body: unknown): Promise<T> {
    const res = await fetch(`${this.baseUrl}${path}`, {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify(body),
    });
    return LingKeyClient.readJson<T>(res);
  }

  private static async readJson<T>(res: Response): Promise<T> {
    const text = await res.text();
    let data: Record<string, unknown> = {};
    try { data = text ? JSON.parse(text) : {}; } catch { /* non-JSON error page */ }
    if (!res.ok) throw new LingKeyError(String(data.error ?? `http_${res.status}`), res.status);
    return data as T;
  }

  /** Public signing keys (JWKS). Cache them in your app to verify leases offline. */
  async fetchJwks(): Promise<Jwk[]> {
    const res = await fetch(`${this.baseUrl}/v2/jwks`);
    const data = await LingKeyClient.readJson<{ keys: Jwk[] }>(res);
    return data.keys;
  }

  async issueChallenge(purpose: string, deviceKeyId?: string): Promise<{ challenge_id: string; nonce: string; server_unix: number }> {
    const localBefore = Math.floor(Date.now() / 1000);
    const ch = await this.postJson<{ challenge_id: string; nonce: string; server_unix: number }>("/v2/challenges", {
      tenant: this.tenant,
      purpose,
      device_key_id: deviceKeyId ?? null,
    });
    this.clockOffsetSeconds = ch.server_unix - localBefore;
    return ch;
  }

  private async signPop(
    purpose: string,
    challengeId: string,
    nonce: string,
    deviceKeyId: string,
    privateKey: CryptoKey,
    bodyFields: string[],
  ): Promise<{ timestamp: number; signature: string }> {
    const ts = this.syncedUnixNow();
    const digest = await sha256Hex(canonicalEncode(bodyFields));
    const msg = canonicalEncode(["qg-pop-v2", purpose, this.tenant, challengeId, nonce, deviceKeyId, String(ts), digest]);
    const sig = new Uint8Array(await crypto.subtle.sign("Ed25519", privateKey, msg));
    return { timestamp: ts, signature: base64UrlEncode(sig) };
  }

  async activate(params: {
    productCode: string;
    licenseKey: string;
    clientBuild?: string;
    fingerprintLabel?: string;
    device: DeviceIdentity;
  }): Promise<LeaseResponse> {
    const prod = params.productCode.trim().toLowerCase();
    const build = (params.clientBuild ?? "").trim();
    const fp = (params.fingerprintLabel ?? "").trim();
    const ch = await this.issueChallenge("activate", params.device.deviceKeyId);
    const pop = await this.signPop("activate", ch.challenge_id, ch.nonce, params.device.deviceKeyId, params.device.keyPair.privateKey, [
      prod,
      normalizeLicenseKey(params.licenseKey),
      build,
      fp,
    ]);
    return this.postJson<LeaseResponse>("/v2/leases/activate", {
      tenant: this.tenant,
      product_code: prod,
      license_key: params.licenseKey,
      client_build: build,
      fingerprint_label: fp,
      challenge_id: ch.challenge_id,
      nonce: ch.nonce,
      device_public_key: params.device.publicKeyBase64Url,
      timestamp_unix: pop.timestamp,
      signature: pop.signature,
    });
  }

  async renew(params: {
    leaseId: string;
    refreshToken: string;
    clientBuild?: string;
    device: DeviceIdentity;
  }): Promise<LeaseResponse> {
    const build = (params.clientBuild ?? "").trim();
    const ch = await this.issueChallenge("renew", params.device.deviceKeyId);
    const pop = await this.signPop("renew", ch.challenge_id, ch.nonce, params.device.deviceKeyId, params.device.keyPair.privateKey, [
      params.leaseId.trim(),
      params.refreshToken,
      build,
    ]);
    return this.postJson<LeaseResponse>("/v2/leases/renew", {
      tenant: this.tenant,
      lease_id: params.leaseId.trim(),
      refresh_token: params.refreshToken,
      client_build: build,
      challenge_id: ch.challenge_id,
      nonce: ch.nonce,
      device_public_key: params.device.publicKeyBase64Url,
      timestamp_unix: pop.timestamp,
      signature: pop.signature,
    });
  }

  /** Release this device's seat (e.g. on uninstall or "sign out"). */
  async deactivate(params: { leaseId: string; device: DeviceIdentity }): Promise<{ deactivated: boolean; lease_id: string }> {
    const leaseId = params.leaseId.trim();
    const ch = await this.issueChallenge("deactivate", params.device.deviceKeyId);
    const pop = await this.signPop("deactivate", ch.challenge_id, ch.nonce, params.device.deviceKeyId, params.device.keyPair.privateKey, [leaseId]);
    return this.postJson("/v2/leases/deactivate", {
      tenant: this.tenant,
      lease_id: leaseId,
      challenge_id: ch.challenge_id,
      nonce: ch.nonce,
      device_public_key: params.device.publicKeyBase64Url,
      timestamp_unix: pop.timestamp,
      signature: pop.signature,
    });
  }

  /** Verify a lease envelope against a set of JWKS keys (picks the key by `key_id`). Works offline. */
  static async verifyEnvelopeWithJwks<T = Record<string, unknown>>(
    envelope: SignedEnvelope,
    keys: Jwk[],
    maxClockSkewSeconds = 60,
    nowUnix = Math.floor(Date.now() / 1000),
  ): Promise<{ valid: boolean; payload?: T; error?: string }> {
    const key = keys.find((k) => k.kid === envelope.key_id);
    if (!key) return { valid: false, error: "unknown_key_id" };
    return LingKeyClient.verifyEnvelopeOffline<T>(envelope, key.x, maxClockSkewSeconds, nowUnix);
  }

  static async verifyEnvelopeOffline<T = Record<string, unknown>>(
    envelope: SignedEnvelope,
    issuerPublicKeyBase64Url: string,
    maxClockSkewSeconds = 60,
    nowUnix = Math.floor(Date.now() / 1000),
  ): Promise<{ valid: boolean; payload?: T; error?: string }> {
    if (envelope.algorithm !== "Ed25519") return { valid: false, error: "unsupported_algorithm" };
    const pubKey = await crypto.subtle.importKey("raw", base64UrlDecode(issuerPublicKeyBase64Url), { name: "Ed25519" }, false, ["verify"]);
    const input = enc.encode(`${envelope.algorithm}.${envelope.key_id}.${envelope.payload_base64_url}`);
    const ok = await crypto.subtle.verify("Ed25519", pubKey, base64UrlDecode(envelope.signature_base64_url), input);
    if (!ok) return { valid: false, error: "invalid_signature" };
    const payload = JSON.parse(dec.decode(base64UrlDecode(envelope.payload_base64_url))) as T & { not_before_unix: number; expires_at_unix: number };
    if (payload.not_before_unix > nowUnix + maxClockSkewSeconds || isExpired(payload.expires_at_unix + maxClockSkewSeconds, nowUnix)) {
      return { valid: false, payload, error: "outside_active_window" };
    }
    return { valid: true, payload };
  }
}

/** @deprecated Renamed to LingKeyClient (the project was formerly QilingGate). */
export const QilingGateClient = LingKeyClient;
/** @deprecated Renamed to LingKeyClient. */
export type QilingGateClient = LingKeyClient;
