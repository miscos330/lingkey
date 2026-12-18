# LingKey 生产部署指南

本指南用一台 Linux 服务器，在大约 10 分钟内部署一套带 HTTPS 的 LingKey。部署内容包括：

- **Caddy**：自动申请和续期 HTTPS 证书，作为对外唯一入口（80/443 端口）。
- **LingKey**：授权网关本体，不直接暴露在公网上。
- **数据库**：默认使用 SQLite，适合单机和中小规模；也可以选用随附的 PostgreSQL 17。

[English version](./deploy.md)

## 1. 准备工作

| 项目 | 要求 |
| --- | --- |
| 服务器 | Linux，1 核 1 GB 内存起步，带公网 IP |
| 软件 | Docker 24+，Docker Compose v2.20+，`openssl`，`git` |
| 域名 | 一个子域名（如 `gate.example.com`），A/AAAA 记录指向服务器 |
| 端口 | 防火墙或安全组放行 TCP 80、TCP 443、UDP 443 |

服务器上还没有 Docker 时，可以这样安装：

```bash
curl -fsSL https://get.docker.com | sh
```

## 2. 部署

```bash
git clone https://github.com/miscos330/lingkey.git
cd lingkey

# 生成 deploy/.env：自动生成 pepper、管理员密码和监控令牌
./deploy/init.sh gate.example.com
# 想用 PostgreSQL 时：./deploy/init.sh gate.example.com --postgres

docker compose -f deploy/docker-compose.yml up -d
docker compose -f deploy/docker-compose.yml ps
```

`init.sh` 会把管理员密码打印在终端上，**请立即记下来**。几十秒后访问 `https://gate.example.com/`，用 `admin` 和这个密码登录管理控制台。

> **务必把 `deploy/.env` 备份到安全的地方。** 文件里的 `LINGKEY_PEPPER` 用于计算卡密哈希和加密签名密钥。pepper 一旦丢失，所有已发出的卡密都会失效，数据库备份也无法再使用。

想先在本机试一下，可以用 `./deploy/init.sh localhost`。这时 Caddy 使用自签证书，浏览器会提示证书不受信任。

## 3. 首次使用

1. 在控制台“产品”页创建产品，例如 `my-app`。
2. 在“许可证”页批量生成卡密，卡密只显示一次。
3. 在你的软件里接入 SDK（C++ / TypeScript / Python，见 `sdks/`），服务地址填 `https://gate.example.com`。
4. 如果要接入支付，在 `deploy/.env` 里设置 `LINGKEY_STRIPE_WEBHOOK_SECRET` 或 `LINGKEY_PROVISION_WEBHOOK_SECRET`，然后执行 `docker compose -f deploy/docker-compose.yml up -d` 让配置生效。

## 4. 备份与恢复

```bash
./deploy/backup.sh                          # 生成 deploy/backups/lingkey-backup-<时间>.tar.gz
./deploy/restore.sh deploy/backups/lingkey-backup-XXXX.tar.gz
```

- 备份包里有 `.env`（含 pepper）、`/data` 数据卷（SQLite 数据库和签名密钥库）；使用 PostgreSQL 时还有一份 `pg_dump`。
- 备份时网关会暂停几秒，以保证 SQLite 文件一致。
- **备份包等同于密钥**：拿到备份包的人可以签发有效的卡密。请加密保存，并定期复制到服务器以外的地方。
- 恢复时，如果当前 `deploy/.env` 的 pepper 和备份里的不一致，脚本会拒绝执行，避免恢复出无法验证的数据。

每天凌晨 3 点自动备份并保留 14 天的示例（写入 `crontab -e`）：

```cron
0 3 * * * cd /path/to/lingkey && ./deploy/backup.sh && find deploy/backups -name '*.tar.gz' -mtime +14 -delete
```

## 5. 升级

```bash
cd lingkey
./deploy/backup.sh                          # 升级前先备份
git pull
docker compose -f deploy/docker-compose.yml pull
docker compose -f deploy/docker-compose.yml up -d
```

默认使用 `ghcr.io/miscos330/lingkey:latest`。如果想固定版本，在 `deploy/.env` 里设置 `LINGKEY_IMAGE_TAG=v0.3.1`。想从源码构建时，执行 `docker compose -f deploy/docker-compose.yml up -d --build`。

### 从 QilingGate 0.3.0 升级

项目在 0.3.1 改名为灵钥 LingKey。原来的 `deploy/.env` 不用改也能继续用（旧的 `QILING_*` 名字仍然有效）。按上面的步骤升级时，把最后一步改成 `up -d --remove-orphans` 执行一次，旧的 `qiling-gate` 容器会被换成使用同一批数据卷的 `lingkey` 容器。如果想顺便把配置改成新名字：`sed -i 's/^QILING_/LINGKEY_/' deploy/.env`。

## 6. 使用 Cloudflare 代理（橙色云朵）

1. 在 Cloudflare 的 SSL/TLS 设置里选择 **Full (strict)**。
2. 在 `deploy/.env` 里设置 `LINGKEY_CLIENT_IP_HEADER=CF-Connecting-IP`，限流才能拿到访客的真实 IP。
3. **必须**在防火墙里把 80/443 端口限制为只允许 [Cloudflare 的 IP 段](https://www.cloudflare.com/ips/) 访问。否则有人可以绕过 Cloudflare 直连你的服务器，并伪造这个请求头。

## 7. 已经在用 Nginx 等其他反向代理

可以不用自带的 Caddy，只运行网关，并把端口绑定在本机。新建 `deploy/docker-compose.override.yml`：

```yaml
services:
  caddy:
    profiles: ["disabled"]
  lingkey:
    ports:
      - "127.0.0.1:8080:8080"
```

然后让 Nginx 反代到 `127.0.0.1:8080`，并带上 `X-Forwarded-For` 头。容器默认信任私有网段（`LINGKEY_TRUSTED_PROXIES=private`），这已经覆盖了 Docker 网桥。

## 8. 常见问题

| 现象 | 原因与处理 |
| --- | --- |
| 网关启动后立刻退出，日志提示 `refused to start` | `.env` 里的 pepper 或密码缺失，或者还是示例占位值。重新运行 `init.sh`，或者手动填入真实的值。 |
| 证书申请失败 | 检查域名解析是否指向本机、80/443 端口是否放行，然后用 `docker compose -f deploy/docker-compose.yml logs caddy` 查看详情。 |
| 所有人都收到 429 | 网关没有拿到真实客户端 IP。参考第 6、7 节配置 `LINGKEY_TRUSTED_PROXIES` 或 `LINGKEY_CLIENT_IP_HEADER`。 |
| Webhook 投递失败，提示 `webhook_url_private_address` | 出站 Webhook 只允许发往公网的 https 地址。接收端在内网时，设置 `LINGKEY_WEBHOOK_ALLOW_PRIVATE_NETWORKS=true`。 |
| 查看日志 | `docker compose -f deploy/docker-compose.yml logs -f lingkey` |

## 9. 上线前安全检查

- [ ] `deploy/.env` 已离线备份，文件权限为 600。
- [ ] 已经用管理员密码登录过，并在“管理员”页为其他人创建了权限更小的账号（operator / auditor）。
- [ ] 已配置 `backup.sh` 定时任务，备份会复制到异地。
- [ ] 服务器只对外开放 22、80、443 端口。
- [ ] Prometheus 采集 `/metrics` 时带上了 `LINGKEY_METRICS_TOKEN`。
