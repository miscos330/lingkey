# 快速开始

灵钥由两部分组成：你自己运行的**服务端**（保存产品和卡密，并给租约签名），以及集成在你软件里的 **SDK**（在用户电脑上激活卡密，并校验签名租约）。

## 1. 运行服务端

本地快速试用（需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)，重启后数据会丢失）：

```bash
git clone https://github.com/miscos330/lingkey.git && cd lingkey
LINGKEY_DEV_MODE=true LINGKEY_ADMIN_PASSWORD='LocalDevPassw0rd!' \
  dotnet run --project server/QilingGate.Server/QilingGate.Server.csproj
```

打开 <http://127.0.0.1:8080/>，用 `admin` 登录。要部署带 HTTPS 的正式服务器，请看[生产部署](../deploy.zh-CN)，大约十分钟就能完成。

## 2. 创建产品和卡密

在后台操作：**产品 → 新建产品**（产品的 *code*，例如 `my-app`，就是你的软件发给服务端的标识），然后在**授权 → 签发**里为这个产品生成卡密。也可以用命令行：

```bash
LINGKEY_URL=http://127.0.0.1:8080 LINGKEY_ADMIN_PASSWORD='LocalDevPassw0rd!' node scripts/demo-license.mjs my-app
# {"product_code":"my-app","license_key":"MY-XXXXX-XXXXX-XXXXX-XXXXX"}
```

## 3. 在软件里校验授权

```bash
npm install lingkey            # 或：pip install "lingkey[crypto]"
```

```ts
import { LingKeyClient, generateDeviceIdentity } from 'lingkey'

const client = new LingKeyClient('http://127.0.0.1:8080')
const device = await generateDeviceIdentity()     // 需要持久化保存，见接入指南
const lease = await client.activate({ productCode: 'my-app', licenseKey: 'MY-XXXXX-...', device })
const check = await LingKeyClient.verifyEnvelopeWithJwks(lease.envelope, await client.fetchJwks())
console.log(check.valid ? '已授权' : `未授权：${check.error}`)
```

[给软件接入授权](./integration) 讲了完整流程：保存设备密钥、续期、离线使用和释放席位。可运行的完整代码在 [`examples/`](https://github.com/miscos330/lingkey/tree/main/examples)。

## 4. 自动发卡

把 Stripe Webhook 指向 `https://<你的服务器>/v2/hooks/stripe`，或者让你的商城调用通用的 HMAC Webhook `POST /v2/hooks/provision`。详见 [HTTP API](../api)。
