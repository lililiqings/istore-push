# 更新日志

## 客户端 1.0.0 — 2026-12-03

应用改名为 **istore推送**，按应用市场要求重做首屏。

- 应用名 `istore推送`，包名 `io.github.lililiqings.istorepush`（对应 AGC 需同包名）
- 全新分层图标（前景 + 背景 1024×1024）与启动图标
- 首屏只保留两件事：**推送地址** + **调用口令**；设备别名自动取机型名
- 地址与口令存进本机 preferences，下次打开自动带出并重新注册
- 去掉手填 Token、复制 Token 等调试入口，改为「已连接 / 未连接」状态
- 地址自动补 `http://`、去末尾斜杠，口令去首尾空格
- 补充 `PRIVACY.md`：只申请网络与通知权限，不接入统计/广告 SDK

## 1.0.7 — 2026-12-03

iStore 上架准备版。

- 包结构改为标准 `luci.mk` 源码包，补 `Makefile`、`conffiles`、`postinst`、`prerm`
- `/etc/config/harmonypush` 默认值全部脱敏：`project_id` / `key_id` / `sub_account` / `api_key` 留空
- 首次启动自动生成 16 位随机 `api_key`，避免接口裸奔
- `/etc/config/harmonypush` 加入 `conffiles`，opkg 升级不再覆盖用户配置
- 容器镜像获取顺序：本地 → `docker pull` → 本地构建；支持把镜像换成远端仓库地址
- 新增 iStore 元数据 `app-meta-harmonypush/`（Makefile / logo.png / config.sh）
- 修复 init 脚本中 `datadir` 兜底值仍是旧 U 盘路径的问题
- 源码与客户端默认值、界面占位符统一脱敏

## 1.0.6 — 2026-12-02

- 更名：`luci-app-homepush` → `luci-app-harmonypush`，菜单改为「鸿蒙推送服务」
- 新增一次性页面令牌 `X-Page-Token`，网页测试页不再需要手填口令
- 运行数据迁到 `/etc/harmonypush/configs`，`postinst` 自动建目录并搬旧数据
- 包内新增 `/usr/bin/harmonypush-push`，自动读 UCI 口令，支持 `--call` 来电模式

## 1.0.0 — 2026-12-01

- 首个可用版本：LuCI 插件 + 容器托管 + 华为 Push Kit V3 直推
