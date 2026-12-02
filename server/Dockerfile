# 鸿蒙推送服务镜像（harmonypush）
# 基础镜像用 MCR（微软官方），国内路由可直接拉取，不需要 Docker Hub
FROM mcr.microsoft.com/dotnet/aspnet:10.0

WORKDIR /app

# 只拷贝发布产物，镜像最干净
COPY publish/ ./

# 设备 Token 注册表落在挂载卷里，容器重建不丢
VOLUME ["/data"]

ENV ASPNETCORE_URLS=http://0.0.0.0:8090 \
    ASPNETCORE_ENVIRONMENT=Production \
    HuaweiPush__DeviceStorePath=/data/devices.json \
    TZ=Asia/Shanghai

EXPOSE 8090

ENTRYPOINT ["dotnet", "HuaweiPushServer.dll"]
