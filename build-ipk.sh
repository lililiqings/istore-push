#!/bin/sh
# 构建 luci-app-harmonypush 的 ipk
# 在任意 Linux / iStoreOS / WSL 下执行：sh build-ipk.sh
# 说明：用系统 tar 打包，权限位与 opkg 兼容；Windows 原生命令行请用 WSL 执行本脚本。
set -e

VERSION=1.0.7
RELEASE=1
ARCH=all
NAME="luci-app-harmonypush_${VERSION}-${RELEASE}_${ARCH}.ipk"
BASE=$(cd "$(dirname "$0")" && pwd)
PKG="$BASE/luci-app-harmonypush"
OUT="$BASE/dist"
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

mkdir -p "$OUT" "$WORK/root" "$WORK/ctl"
cp -a "$PKG/root/." "$WORK/root/"

chmod 755 "$WORK/root/etc/init.d/harmonypush" \
          "$WORK/root/usr/libexec/harmonypush-run" \
          "$WORK/root/usr/bin/harmonypush-push"
chmod 644 "$WORK/root/etc/config/harmonypush" \
          "$WORK/root/usr/share/luci/menu.d/luci-app-harmonypush.json" \
          "$WORK/root/usr/share/rpcd/acl.d/luci-app-harmonypush.json" \
          "$WORK/root/www/luci-static/resources/view/harmonypush/main.js"

cat > "$WORK/ctl/control" <<EOF
Package: luci-app-harmonypush
Version: $VERSION-$RELEASE
Depends: libc, luci-base, docker
Conflicts: luci-app-homepush
Source: https://github.com/lililiqings/istore-push
SourceName: luci-app-harmonypush
License: MIT
Section: luci
Category: LuCI
Subcategory: Services
Title: HarmonyOS Push Service
Maintainer: lililiqings
Architecture: $ARCH
Installed-Size: 0
Description: 鸿蒙推送服务：iStoreOS 接到来电/事件后，经自建服务直推华为 Push Kit V3 到鸿蒙手机。
EOF

printf '/etc/config/harmonypush\n' > "$WORK/ctl/conffiles"

cat > "$WORK/ctl/postinst" <<'EOF'
#!/bin/sh
[ -n "${IPKG_INSTROOT}" ] && exit 0
mkdir -p /etc/harmonypush/configs
chmod 700 /etc/harmonypush /etc/harmonypush/configs 2>/dev/null
[ -f /etc/harmonypush/configs/devices.json ] && chmod 600 /etc/harmonypush/configs/devices.json
[ -f /etc/harmonypush/configs/service-account-private.pem ] && chmod 600 /etc/harmonypush/configs/service-account-private.pem
chmod 755 /etc/init.d/harmonypush /usr/libexec/harmonypush-run /usr/bin/harmonypush-push 2>/dev/null
chmod 644 /etc/config/harmonypush 2>/dev/null
/etc/init.d/harmonypush enable >/dev/null 2>&1
/etc/init.d/harmonypush restart >/dev/null 2>&1
exit 0
EOF

cat > "$WORK/ctl/prerm" <<'EOF'
#!/bin/sh
[ -n "${IPKG_INSTROOT}" ] && exit 0
/etc/init.d/harmonypush stop >/dev/null 2>&1
/etc/init.d/harmonypush disable >/dev/null 2>&1
exit 0
EOF

chmod 755 "$WORK/ctl/postinst" "$WORK/ctl/prerm"

printf '2.0\n' > "$WORK/debian-binary"
tar -czf "$WORK/control.tar.gz" -C "$WORK/ctl" .
tar -czf "$WORK/data.tar.gz" -C "$WORK/root" .
rm -f "$OUT/$NAME"
tar -czf "$OUT/$NAME" -C "$WORK" debian-binary control.tar.gz data.tar.gz
echo "built: $OUT/$NAME"
