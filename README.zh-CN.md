# 灵钥 LingKey

[![CI](https://github.com/miscos330/lingkey/actions/workflows/ci.yml/badge.svg)](https://github.com/miscos330/lingkey/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/miscos330/lingkey)](https://github.com/miscos330/lingkey/releases)
[![License](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](./LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-512bd4.svg)](https://dotnet.microsoft.com/)

**面向独立开发者和小团队的开源自托管软件授权服务。**
卡密授权、设备激活、离线许可、下载签名，一条命令部署在你自己的服务器上。

[文档站](https://miscos330.github.io/lingkey/zh/getting-started) · [English](./README.md) · [部署指南](./docs/deploy.zh-CN.md) · [功能详解](./docs/features.zh-CN.md) · [协议规范](./docs/protocol-v2.md) · [更新日志](./CHANGELOG.md)

> 本项目原名 **QilingGate（器灵）**。已有部署无需修改即可继续运行，旧的 `QILING_*` 配置仍然有效，详见[更新日志](./CHANGELOG.md)。

## 为什么选灵钥

- **密钥和数据都在你手里，没有按席位收费。** Apache-2.0 开源，单个二进制或 Docker 镜像即可运行；默认 SQLite 开箱即用，规模变大后可切换到 PostgreSQL 17。不会向任何第三方回传数据。
- **难破解，好接入。** 每次激活都绑定客户端的 Ed25519 设备密钥，并要求签名服务端的一次性挑战，只拿到卡密本身无法使用。租约、离线许可和下载令牌都带签名，客户端可以本地校验。提供 **C++（支持 Windows）、TypeScript、Python** SDK。
- **从付款到发卡，不用自己写胶水代码。** 原生对接 Stripe，也支持通用 HMAC Webhook，自动签发、暂停、吊销授权。自带中英双语管理后台、多角色权限、审计日志和 Prometheus 监控。

## 快速开始

准备一台 Linux 服务器，域名解析到这台机器，并开放 80 和 443 端口：

```bash
git clone https://github.com/miscos330/lingkey.git && cd lingkey
./deploy/init.sh license.example.com      # 生成带新密钥的 deploy/.env（加 --postgres 使用 PostgreSQL）
docker compose -f deploy/docker-compose.yml up -d
```

打开 `https://license.example.com/`，用 `init.sh` 打印出来的管理员密码登录。HTTPS 证书、备份（`./deploy/backup.sh`）和升级见[部署指南](./docs/deploy.zh-CN.md)。

只想在本地试一下（需要 .NET 10 SDK，重启后数据会丢失）：

```bash
LINGKEY_DEV_MODE=true LINGKEY_ADMIN_PASSWORD='LocalDevPassw0rd!' \
  dotnet run --project server/QilingGate.Server/QilingGate.Server.csproj
# 控制台 http://127.0.0.1:8080/ · API 文档 /docs · OpenAPI /openapi/v1.json
```

然后用 SDK 给你的软件接入授权（完整示例见 [examples](./examples)）：

```bash
npm install lingkey            # TypeScript / JavaScript（Node、Electron、Bun、Deno）
pip install "lingkey[crypto]"  # Python
```

[Releases](https://github.com/miscos330/lingkey/releases) 页面提供 Windows x64、Linux x64、Linux arm64 的预编译包，镜像为 `ghcr.io/miscos330/lingkey`（amd64 + arm64）。

## 功能一览

| | |
|---|---|
| **授权** | 卡密、并发席位、自动过期回收的租约、单设备解绑、暂停与吊销 |
| **客户端安全** | Ed25519 设备持有证明、签名租约、离线 `.qlic` 许可、加密内容密钥、下载签名（[边缘下载网关](./edge/artifact-gate)） |
| **支付对接** | Stripe Webhook（幂等去重）、通用 HMAC 发卡 Webhook、带 SSRF 防护的事件推送 |
| **运维** | 中英双语后台、owner / operator / auditor 三级角色、防篡改审计链、限流、`/metrics`、健康检查 |
| **部署** | 一条命令的 Docker 部署（Caddy 自动 HTTPS）、SQLite 或 PostgreSQL 17、备份恢复脚本、多架构镜像 |

## 和其他方案对比

| | 灵钥 LingKey | 商业授权 SaaS | 自己从零写 |
|---|---|---|---|
| 成本 | 免费，用自己的服务器 | 按月付费，常按授权数或席位计费 | 自己的时间 |
| 数据存放 | 你的服务器 | 厂商的云 | 你的服务器 |
| 设备绑定、签名激活 | 内置 | 视产品而定 | 往往省略 |
| 离线许可 | 内置 | 视产品而定 | 很难做对 |
| 支付回调 | Stripe + 通用 Webhook | 通常内置 | 自己写 |
| 源代码 | Apache-2.0 | 闭源或仅源码可见 | 自己的 |

## 配套项目

- [qiling-storefront](https://github.com/miscos330/qiling-storefront)：自托管发卡商城，通过灵钥的发卡 Webhook 自动发放卡密。
- [qiling-account](https://github.com/miscos330/qiling-account)：用户账号与桌面端设备码登录。
- [qiling-tg-support](https://github.com/miscos330/qiling-tg-support)：Telegram 客服与 FAQ 机器人。

## 开发

```bash
dotnet test QilingGate.sln -c Release
```

内部项目名和命名空间暂时仍是 `QilingGate`，会在之后的版本中改名。贡献方式见 [CONTRIBUTING.md](./CONTRIBUTING.md)，安全漏洞请按 [SECURITY.md](./SECURITY.md) 私下报告。

## 许可证

[Apache License 2.0](./LICENSE)
