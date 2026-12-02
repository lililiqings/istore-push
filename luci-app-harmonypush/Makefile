#
# luci-app-harmonypush - HarmonyOS Push Service for iStoreOS / OpenWrt
#
# 本文件用于 OpenWrt buildroot（iStore 官方构建也会读它）。
# 本地不打 buildroot 时可用仓库根的 build-ipk.ps1 / build-ipk.sh 直接出包。
#
include $(TOPDIR)/rules.mk

PKG_NAME:=luci-app-harmonypush
PKG_VERSION:=1.0.7
PKG_RELEASE:=1

PKG_LICENSE:=MIT
PKG_MAINTAINER:=lililiqings

LUCI_TITLE:=HarmonyOS Push Service
LUCI_TITLE.zh-cn:=鸿蒙推送服务
LUCI_DESCRIPTION:=\
 Receive call/SMS events on iStoreOS and push them to HarmonyOS phones through Huawei Push Kit V3.
LUCI_DESCRIPTION.zh-cn:=\
 在 iStoreOS 上接管手机来电/事件，通过华为 Push Kit V3 直推鸿蒙手机系统通知，不经过第三方推送平台。
LUCI_DEPENDS:=+docker
LUCI_PKGARCH:=all

define Package/$(PKG_NAME)/conffiles
/etc/config/harmonypush
endef

define Package/$(PKG_NAME)/postinst
#!/bin/sh
[ -n "$${IPKG_INSTROOT}" ] && exit 0
mkdir -p /etc/harmonypush/configs
chmod 700 /etc/harmonypush /etc/harmonypush/configs 2>/dev/null
/etc/init.d/harmonypush enable >/dev/null 2>&1
/etc/init.d/harmonypush restart >/dev/null 2>&1
exit 0
endef

define Package/$(PKG_NAME)/prerm
#!/bin/sh
[ -n "$${IPKG_INSTROOT}" ] && exit 0
/etc/init.d/harmonypush stop >/dev/null 2>&1
/etc/init.d/harmonypush disable >/dev/null 2>&1
exit 0
endef

include $(TOPDIR)/feeds/luci/luci.mk

# call BuildPackage - OpenWrt buildroot signature
