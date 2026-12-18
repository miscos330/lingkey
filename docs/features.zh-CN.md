# 灵钥 LingKey 功能详解

简要介绍见 [README](https://github.com/miscos330/lingkey/blob/main/README.zh-CN.md)，本页列出工程细节。


- **极简架构（4 个核心项目 + 单二进制部署）**：内置 Public Protocol v2 API、Admin API、交互式文档（`/docs`）、OpenAPI 3.1（`/openapi/v1.json`）、Prometheus 指标（`/metrics`）与 **EN / 中文双语** 亮/暗 Web 管理控制台；默认 SQLite WAL 开箱即用，一行环境变量切 PostgreSQL 17。
- **内置 Ed25519 签名与零停机轮换**：密钥库使用 `LINGKEY_PEPPER` 派生的 HKDF 密钥做 AES-256-GCM 静态加密；可选对接 HashiCorp Vault Transit，全链路异步 + TTL 正向缓存 + 有界未知 `kid` 负向缓存（防伪造 `kid` 打爆上游）。
- **真实设备密钥 PoP（Proof-of-Possession）**：每次激活、续期、释放、签发下载令牌、封装内容密钥与离线许可签出，均需客户端使用 Ed25519 设备私钥对服务端一次性挑战（带 `server_unix` 时钟锚点与长度前缀规范化编码）签名。
- **彻底解决历史高并发与稳定性痛点**：
  - 签名与数据库锁解耦，**绝不对 `products` 表加 `FOR UPDATE` 排他锁**。
  - 并发席位统计严格过滤 `expires_at_unix > now`，客户端崩溃/断电自动回收席位。
  - 两阶段原子续期（先校验 → 锁外签名 → CAS 原子切换），签名失败不污染数据库，且提供 15 秒同设备幂等重试窗口，不再因网络丢包误判重放踢爆全员。
  - **单设备解绑不自增 `session_epoch`**，同卡密其他在线设备不受影响。
  - 所有租约派生动作（下载 Grant / 内容密钥信封 / 离线许可）实时回查数据库吊销状态与 `session_epoch`。
  - 管理端 `Step-Up` 二次验证有效期强制限制在 `1–30` 分钟（默认 `10` 分钟）；CSRF Token 仅驻留前端内存（严禁写入 `localStorage`）；非法 Cookie 仅做只读查询，零写库。
- **多管理员 RBAC 与生产级防护（`v0.2.0`）**：
  - 支持 **`owner` > `operator` > `auditor`** 三级角色权限（`/admin/api/users`，禁止自删当前管理员）。
  - 内置按 IP 固定窗口限流（认证默认 `30/min`、公开 API 默认 `180/min`，超限返回 `429 rate_limit_exceeded`）。
  - Prometheus `GET /metrics` 实时指标端点，支持可选 Bearer Token 恒定时间鉴权（`LINGKEY_METRICS_TOKEN`）。
  - 控制台内置产品行内编辑、许可搜索/状态筛选/防注入 CSV 导出、离线 `.qlic` 验签面板与 Webhook 投递日志。
- **通用 Webhook + 原生 Stripe 支付对接**：支持平台无关的 `POST /v2/hooks/provision`（HMAC-SHA256）以及原生 `POST /v2/hooks/stripe`（恒定时间 `Stripe-Signature` `t`/`v1` 多密钥轮换验签与 `±300s` 防重放，覆盖下单发卡与退款/退订自动吊销）。
- **防篡改 SHA-256 审计链**：所有字段先归一化再计算长度前缀哈希并原样落库，控制台一键校验全链完整性；CI 已接入真实 PostgreSQL 17 集成测试与全链路 HTTP E2E。


## 仓库结构

```text
lingkey/
├── server/
│   ├── QilingGate.Domain/    # Pure models, Protocol v2 framing, clock policy, crypto, AuditChain
│   ├── QilingGate.Signing/   # LocalEd25519Signer, CachedSignerAdapter, optional VaultTransitSigner
│   ├── QilingGate.Storage/   # Unified IGateStore + SQLite & PostgreSQL linear migrations (001_initial.sql)
│   ├── QilingGate.Server/    # Minimal API host, /metrics, /docs, RBAC & bilingual Web Console (wwwroot/)
│   └── QilingGate.Tests/     # xUnit v3 unit + real PostgreSQL 17 integration tests
├── edge/artifact-gate/       # Optional Cloudflare Worker + R2 + 256-shard Durable Object download gate
├── sdks/
│   ├── cpp/                  # Standalone C++20 header library + Windows CNG/WinHTTP RAII + CMake
│   ├── typescript/           # Zero-dependency WebCrypto Ed25519 SDK (Node 20+ / Bun / Deno)
│   └── python/               # Clean Python 3.10+ SDK
├── scripts/                  # Live HTTP E2E smoke test script (Node 22+)
├── deploy/                   # Dockerfile, docker-compose.yml (SQLite / --profile postgres), .env.example
└── docs/                     # Protocol v2 specification and security fix ledger
```

