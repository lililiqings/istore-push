# This is free software, licensed under the MIT License.
include $(TOPDIR)/rules.mk
PKG_VERSION:=1.0.7
PKG_RELEASE:=1
META_TITLE:=鸿蒙推送服务
META_TITLE.en:=HarmonyOS Push Service
META_DEPENDS:=+luci-app-harmonypush +docker
META_DESCRIPTION:=在 iStoreOS 上接听手机来电/接收事件，经自建服务直推华为 Push Kit V3，鸿蒙手机弹出系统通知。不经过 Server酱、PushPlus 等第三方推送平台。
META_DESCRIPTION.en:=Receive call/event notifications on iStoreOS and push them to HarmonyOS phones through Huawei Push Kit V3, with your own server only.
META_AUTHOR:=lililiqings
META_ARCH:=x86_64 aarch64
META_TAGS:=nas service
META_LUCI_ENTRY:=/cgi-bin/luci/admin/services/harmonypush
META_WEBSITE:=https://github.com/lililiqings/istore-push
META_AUTOCONF:=enable
META_UCI:=harmonypush
include ../../meta.mk
# call BuildPackage - OpenWrt buildroot signature
