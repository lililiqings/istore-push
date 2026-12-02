# 鸿蒙推送服务（luci-app-harmonypush）

在 iStoreOS / OpenWrt 软路由上跑一个自建的推送服务，把「手机来电、NAS 告警、脚本事件」直接推到鸿蒙手机的系统通知栏。

全程只用华为 Push Kit V3，**不经过 Server酱、PushPlus、Bark 等第三方推送平台**，也不依赖公网服务器。

- 插件形态：LuCI 应用（服务 → 鸿蒙推送服务），`Architecture: all`
- 服务端：ASP.NET Core（.NET 10）容器，跑在路由的 docker 里
- 客户端：鸿蒙 ArkTS 应用，源码在独立仓库 [`istore-push-app`](https://github.com/lililiqings/istore-push-app)，负责把 Push Token 注册给服务端

## 工作原理

```mermaid
flowchart LR
  A[手机来电 / 脚本事件] -->|Asterisk 或 curl| B[iStoreOS<br/>harmonypush 容器<br/>:8090]
  B -->|PS256 JWT 鉴权| C[华为 Push Kit V3]
  C -->|系统通道| D[鸿蒙手机<br/>通知栏]
  D -.首次注册 Token.-> B
```

服务端只做三件事：收发 Token、换华为的鉴权 Token、调 V3 接口发通知。设备 Token 与 AGC 私钥都落在路由本地 `/etc/harmonypush/configs`，不出局域网。

## 仓库结构

```
luci-app-harmonypush/     OpenWrt 插件源码（Makefile + root/ 文件树）
app-meta-harmonypush/     iStore 元数据（Makefile / logo.png / config.sh），提 PR 用
server/                   C# 服务端源码、Dockerfile、镜像构建脚本
dist/                     构建好的 ipk（不入库）
build-ipk.ps1             不依赖 buildroot 的本地打包脚本（Windows）
build-ipk.sh              同上，Linux 版
```

鸿蒙客户端不在本仓库，见 [`istore-push-app`](https://github.com/lililiqings/istore-push-app)。

## 安装

### 方式一：iStore 市场

应用被 iStore 收录后，直接在「iStore → 全部软件」里搜索「鸿蒙推送」安装。

### 方式二：手动装 ipk

```sh
# 路由上执行
opkg install luci-app-harmonypush_1.0.7-1_all.ipk
```

装完打开 `服务 → 鸿蒙推送服务`，地址形如：

```
http://192.168.1.1/cgi-bin/luci/admin/services/harmonypush/config
```

依赖：`docker`（iStoreOS 自带；原生 OpenWrt 需先装 docker 与 luci-app-dockerman）。

## 首次配置

### 1. 华为 AGC 准备

1. 在 [AppGallery Connect](https://developer.huawei.com/consumer/cn/service/josp/agc/index.html) 建项目，项目设置里记下 **项目 ID**；
2. 在项目下建应用，包名填鸿蒙客户端 `AppScope/app.json5` 里的 `bundleName`（本仓库为 `io.github.lililiqings.istorepush`，改包名必须与 AGC 一致）；
3. 打开 **推送服务（Push Kit）**，选择「V3」协议；
4. 项目设置 → 常规 → **API 密钥 / 服务账号密钥**：创建密钥，下载 `private.json`；
5. 从 `private.json` 里取出三样东西：

| 字段 | 对应插件选项 |
| --- | --- |
| `project_id`（项目设置里） | 项目 ID |
| `key_id` | 密钥 ID |
| `sub_account` | 服务账号 ID |
| `private_key`（整段 PEM） | 存成 `service-account-private.pem` |

### 2. 放私钥

把 PEM 放到路由：

```sh
mkdir -p /etc/harmonypush/configs
vi /etc/harmonypush/configs/service-account-private.pem
chmod 600 /etc/harmonypush/configs/service-account-private.pem
```

或者直接把 PEM 文件拷到该目录并改名。插件刻意不做网页上传私钥的入口，密钥只走文件系统。

### 3. 填 LuCI

`服务 → 鸿蒙推送服务`：

- **项目 ID / 密钥 ID / 服务账号 ID**：填上一步的三个值
- **端口**：默认 8090
- **消息分类**：`DEVICE_REMINDER`（需在 AGC 申请「设备提醒」权益），未申请先用 `MARKETING`（免申请，但每设备每天 2~5 条）
- **测试消息**：打开后走测试额度（每天 1000 条），自用足够

保存并应用，容器会自动重建。

### 4. 手机端

在独立仓库 [`istore-push-app`](https://github.com/lililiqings/istore-push-app) 里，用 DevEco Studio 打开工程编译安装（应用名 **istore推送**，包名 `io.github.lililiqings.istorepush`）。

客户端只有两个要填的东西，别的都自动：

- **推送地址**：`http://<路由IP>:8090`
- **调用口令**：LuCI 里的 `api_key`

填完点「保存并注册」，地址和口令存在本机，下次打开自动带出并重新注册；`/health` 里的 `deviceCount` 变成 1 就通了。

> 包名必须与 AGC 里建的应用一致（`io.github.lililiqings.istorepush`）并开通 Push Kit，否则拿不到 Token（`1000900010` 应用身份非法）。

## 三个「口令」别搞混

| 名称 | 位置 | 用途 |
| --- | --- | --- |
| 网页登录账号 / 密码 | LuCI「网页登录」 | 打开 `http://路由:8090/` 测试页的 Basic 认证，留空则不校验 |
| 调用口令 `api_key` | LuCI「调用口令（X-Api-Key）」 | 脚本、Asterisk、手机注册时带 `X-Api-Key` |
| 页面令牌 `X-Page-Token` | 自动签发，无需配置 | 测试页自己用，30 分钟有效，防止把 api_key 写进网页源码 |

`api_key` 可以随便填，只要**客户端和路由两边一致**；安装时若留空，插件会自动生成 16 位随机口令。

## 命令行推送

包内自带 `/usr/bin/harmonypush-push`，每次运行都现读 `/etc/config/harmonypush`，改了口令不用改脚本：

```sh
harmonypush-push "硬盘告警" "usb6-1 温度 52℃"
harmonypush-push "备份完成" "immich 已同步 128 张" DEVICE_REMINDER
harmonypush-push --call 13800138000 "张三"
```

HTTP 接口（注意字段是 `title` + `body`，写成 `content` 会报 `80100003`）：

```sh
curl -s -X POST http://127.0.0.1:8090/api/push \
  -H "X-Api-Key: 你的api_key" -H "Content-Type: application/json" \
  -d '{"title":"标题","body":"内容","category":"DEVICE_REMINDER"}'
```

| 接口 | 说明 |
| --- | --- |
| `GET /health` | 健康检查，返回配置状态与设备数 |
| `GET /` | 网页测试页（自动签发页面令牌） |
| `POST /api/device/register` | 客户端注册 Push Token |
| `POST /api/push` | 发通知 |
| `POST /api/event/call` | 来电事件，`{"number":"...","name":"..."}` |

## 来电联动（可选）

`router/call-notify.conf` 是 Asterisk 片段，挂到来电上下文里即可：

```
exten => s,n,System(/usr/bin/harmonypush-push --call "${CALLERID(num)}" "")
```

## 镜像

插件默认用本地镜像 `harmonypush:2.1`。启动时会按「本地已有 → `docker pull` → 本地构建」的顺序找镜像。

自己构建：

```sh
cd server
./build-image.sh linux-arm64        # 路由是 arm64；x86 软路由用 linux-x64
```

路由上没有源码时，把 LuCI 里的「镜像」改成你发布到仓库的地址，例如 `lililiqings/harmonypush:2.1`，插件会直接拉取。

## 打包 ipk

```sh
# Linux / WSL / 软路由上
sh build-ipk.sh
```

```powershell
# Windows 原生（PowerShell 7）
pwsh -File .\build-ipk.ps1
```

两种方式产物一致：`dist/luci-app-harmonypush_1.0.7-1_all.ipk`（`dist/` 不入库，发布到 Releases）。

用 OpenWrt buildroot / SDK 构建也可以，插件目录就是标准 `luci.mk` 包：

```sh
cp -r luci-app-harmonypush package/
make package/luci-app-harmonypush/compile V=s
```

## 上架 iStore 的材料

iStore 是人工收录制，需要两份 PR：

1. **元数据** → [`linkease/openwrt-app-meta`](https://github.com/linkease/openwrt-app-meta) 的 `pending` 分支，把 `app-meta-harmonypush/` 整个目录放到 `applications/` 下；
2. **ipk** → [`linkease/istore-repo`](https://github.com/linkease/istore-repo) 的 `pending` 分支，按架构放包（本插件 `all` 架构，一个包即可）。

`app-meta-harmonypush/Makefile` 里已经把 `META_DEPENDS`、`META_LUCI_ENTRY`、`META_AUTOCONF` 按 iStore 规范写好，`logo.png` 为 256×256 图标，`config.sh` 负责安装时写默认值并启动服务。

PR 描述里要勾选：文件已上传、目标分支是 `pending`、元数据仓库 PR 链接、是否开源（是）、代码仓库地址（本仓库）。

## 常见问题

**Q：推送返回 `80100003 Illegal payload`？**
JSON 字段写成了 `content`，服务端要的是 `body`。

**Q：返回 `1000900001`？**
手机端没给应用开通知权限，或 AGC 里 Push Kit 未启用。到「设置 → 通知」里打开本应用的通知。

**Q：升级插件后配置丢了？**
1.0.7 起 `/etc/config/harmonypush` 已列入 `conffiles`，opkg 升级会保留。更早的手工包没有这个声明，升级会覆盖，需要重新填。

**Q：容器起不来？**
`docker logs harmonypush` 看日志；多半是镜像不存在（没构建也没发布）或私钥路径不对。

**Q：卸载会不会删数据？**
不会。`/etc/harmonypush/configs` 里的 Token 与私钥保留，重装即恢复。

## 许可

MIT
