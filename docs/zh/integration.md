# 给软件接入授权

本指南以 TypeScript SDK（`npm install lingkey`）为例。Python SDK（`pip install "lingkey[crypto]"`）的方法相同，只是命名改为下划线风格。完整程序见 [`examples/node`](https://github.com/miscos330/lingkey/tree/main/examples/node) 和 [`examples/python`](https://github.com/miscos330/lingkey/tree/main/examples/python)。

## 基本概念

| 名称 | 含义 |
|---|---|
| **产品** | 你卖的一个软件，用 `code` 标识（例如 `my-app`），并设置默认席位数、租约时长和宽限期。 |
| **卡密** | 用户输入的授权码。属于某个产品，允许 N 台设备（席位）同时使用。 |
| **设备身份** | 在用户电脑上生成的 Ed25519 密钥对。服务端只会看到其中的公钥。 |
| **租约** | 带签名、有时效的凭证，证明这台设备可以运行这个产品。包含 `expires_at_unix` 和 `grace_seconds`。 |
| **刷新令牌** | 每次签发租约时一起返回，用一次换下一份租约，每次都会更换。 |

## 流程

```text
首次启动    activate(卡密, 设备)  ──►  租约 + 刷新令牌（占用一个席位）
每次启动    用缓存的公钥离线校验租约
到期之前    renew(租约 ID, 刷新令牌, 设备)  ──►  新租约 + 新刷新令牌
卸载时      deactivate(租约 ID, 设备)  ──►  释放席位
```

## 1. 每个安装只用一个设备身份

```ts
import { generateDeviceIdentity, exportDeviceIdentity, importDeviceIdentity } from 'lingkey'

const device = saved ? await importDeviceIdentity(saved) : await generateDeviceIdentity()
saved = await exportDeviceIdentity(device)   // 写入应用数据目录，只允许当前用户读取
```

如果每次启动都生成新的设备身份，服务端会把每次启动都当成一台新电脑，席位很快就会用完。拿到这个文件的人可以冒充这台电脑，所以要像保存密码一样保存它（能用系统钥匙串就用钥匙串）。

## 2. 首次激活

```ts
const client = new LingKeyClient('https://license.example.com')
const lease = await client.activate({ productCode: 'my-app', licenseKey, clientBuild: '1.4.0', device })
// 把租约（lease_id、refresh_token、envelope）和设备身份保存在一起
```

`clientBuild` 可以用来禁止旧版本：在产品设置里打开“仅允许指定版本”，并填写允许的版本号。

## 3. 每次启动都校验（离线也可以）

```ts
const keys = await client.fetchJwks()            // 缓存起来，联网时再刷新
const check = await LingKeyClient.verifyEnvelopeWithJwks(lease.envelope, keys)
if (!check.valid) { /* 显示激活界面 */ }
```

租约由服务端签名，无法通过修改内容来延长有效期。`check.payload` 包含 `product_code`、`device_key_id`、`expires_at_unix`、`grace_seconds` 和 `offline`。建议再核对一下 `payload.device_key_id` 是否等于本机保存的设备身份，这样从别的电脑复制过来的租约会被拒绝。

## 4. 到期前续期

```ts
const next = await client.renew({ leaseId: lease.lease_id, refreshToken: lease.refresh_token!, device })
```

比较合适的节奏是：启动时续期一次，之后每过大约一半租约时长再续期一次。断网时可以继续运行到 `expires_at_unix + grace_seconds`，之后再提示用户联网。每次都要保存新的刷新令牌：每个令牌只能用一次，重复使用旧令牌会被拒绝（`refresh_token_reused`）。

## 5. 释放席位

```ts
await client.deactivate({ leaseId: lease.lease_id, device })
```

在“退出登录”或卸载程序里调用。没有续期的租约到期后会自动释放席位，所以崩溃的电脑不会一直占着席位。管理员也可以在后台解绑设备。

## 错误处理

SDK 会抛出 `LingKeyError`，带有 `code` 和 HTTP `status`。界面上需要处理的主要有：

| `code` | 含义 | 建议提示 |
|---|---|---|
| `invalid_license_key`、`license_not_found` | 卡密不存在 | “请检查卡密后重试” |
| `seat_limit_exceeded` | 席位已满 | “请先在其他设备上取消激活” |
| `license_expired` | 授权已到期 | 引导续费或购买 |
| `license_suspended`、`license_revoked`、`lease_revoked` | 被管理员停用或已退款 | “此授权已失效” |
| `lease_expired_beyond_grace`、`refresh_token_reused` | 租约已无法续期 | 用卡密重新激活 |
| `rate_limit_exceeded` | 尝试次数过多 | 稍后重试 |

## 自动发卡

- **Stripe**：把 `checkout.session.completed` 发到 `POST /v2/hooks/stripe`，并在 `metadata.product_code` 里写产品代码（可选 `duration_days`、`max_seats`）。退款和取消订阅会吊销 `metadata.license_id` 指定的授权。
- **任意商城**：调用 `POST /v2/hooks/provision`，见 [HTTP API](../api#provisioning-webhook)。

## 关于破解

授权系统能提高盗版成本，但无法让客户端校验做到绝对不可破解。灵钥让卡密共享和伪造租约变得很难（设备绑定、签名、席位限制）。真正有价值的逻辑或内容，建议放在服务端，或者使用[功能详解](../features.zh-CN)里介绍的加密内容密钥和签名下载。
