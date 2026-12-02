#!/bin/sh
# 构建 harmonypush 服务镜像
# 用法：
#   ./build-image.sh                 # 本机架构（路由上是 arm64 就传 linux-arm64）
#   ./build-image.sh linux-arm64
#   IMAGE=用户名/harmonypush:2.1 ./build-image.sh linux-arm64   # 指定镜像名，便于推仓库
set -e

RID="${1:-linux-arm64}"
IMAGE="${IMAGE:-harmonypush:2.1}"
cd "$(dirname "$0")"

echo "==> publish ($RID)"
dotnet publish HuaweiPushServer/HuaweiPushServer.csproj \
	-c Release -r "$RID" --self-contained false -o publish

echo "==> docker build -t $IMAGE"
docker build -t "$IMAGE" .

echo "==> 完成：$IMAGE"
echo "需要发布到镜像仓库时：docker push $IMAGE"
