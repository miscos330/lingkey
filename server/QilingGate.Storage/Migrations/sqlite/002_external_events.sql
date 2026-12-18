-- QilingGate 002: idempotency ledger for externally triggered license issuance
-- (payment-provider webhooks are delivered at-least-once and retried on timeouts).
-- Idempotent: safe to execute on every startup.
CREATE TABLE IF NOT EXISTS external_events (
  tenant_id TEXT NOT NULL REFERENCES tenants(id) ON DELETE CASCADE,
  provider TEXT NOT NULL,
  event_id TEXT NOT NULL,
  license_id TEXT NOT NULL,
  created_at_unix INTEGER NOT NULL,
  PRIMARY KEY (tenant_id, provider, event_id)
);
