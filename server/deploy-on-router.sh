#!/bin/sh
# ============================================================
# 在 iStoreOS（软路由）上手动部署「鸿蒙推送服务」的脚本
# 用法（把 server 目录整个拷到路由任意位置后，在该目录下执行）：
#   sh deploy-on-router.sh <key_id> <sub_account> <project_id> <api_key>
#
# 前置：AGC 下载的 private.json 里的 private_key 已存成 PEM 放在
#       <本目录>/service-account-private.pem（会被拷到 $APP_DIR/data/）
#
# 说明：现在推荐直接装插件 luci-app-harmonypush，由 procd 托管容器；
#       本脚本仅在没有 LuCI 时手工起容器用，容器/镜像名同样叫 harmonypush。
# ============================================================
set -e

KEY_ID="$1"
SUB_ACCOUNT="$2"
PROJECT_ID="$3"
API_KEY="$4"

APP_DIR="/mnt/usb6-1/apps/harmonypush"
IMAGE="harmonypush:2.1"

if [ -z "$API_KEY" ]; then
  echo "用法：deploy-on-router.sh <key_id> <sub_account> <project_id> <api_key>"
  exit 1
fi

if [ ! -f ./service-account-private.pem ]; then
  echo "缺少 service-account-private.pem（AGC private.json 里的 private_key）"
  exit 1
fi

echo "==> 准备目录 $APP_DIR"
mkdir -p "$APP_DIR/publish" "$APP_DIR/data"

echo "==> 拷贝发布产物与私钥"
cp -r ./publish/. "$APP_DIR/publish/"
cp -f ./Dockerfile "$APP_DIR/Dockerfile"
cp -f ./service-account-private.pem "$APP_DIR/data/service-account-private.pem"
chmod 600 "$APP_DIR/data/service-account-private.pem"

echo "==> 构建镜像（首次需要从 MCR 拉取基础镜像，约 200MB）"
cd "$APP_DIR"
docker build -t "$IMAGE" .

echo "==> 重建容器（顺手清掉历史容器名）"
docker rm -f harmonypush homepush huawei-push >/dev/null 2>&1 || true

docker run -d \
  --name harmonypush \
  --restart unless-stopped \
  -p 8090:8090 \
  -v "$APP_DIR/data:/data" \
  -e HuaweiPush__ProjectId="$PROJECT_ID" \
  -e HuaweiPush__ServiceAccountKeyId="$KEY_ID" \
  -e HuaweiPush__SubAccount="$SUB_ACCOUNT" \
  -e HuaweiPush__ServiceAccountKeyPath=/data/service-account-private.pem \
  -e HuaweiPush__ApiKey="$API_KEY" \
  -e HuaweiPush__DeviceStorePath=/data/devices.json \
  -e HuaweiPush__DefaultCategory=DEVICE_REMINDER \
  -e HuaweiPush__UseTestMessage=true \
  -e TZ=Asia/Shanghai \
  "$IMAGE"

sleep 8
echo "==> 健康检查"
wget -qO- http://127.0.0.1:8090/health || echo "健康检查失败，用 docker logs harmonypush 看日志"
echo
echo "==> 完成。局域网访问 http://<路由IP>:8090/ 可直接网页测试推送"
