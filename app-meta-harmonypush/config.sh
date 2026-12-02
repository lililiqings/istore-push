#!/bin/sh
# iStore 安装/开关时由 istorea 调用
#   ISTORE_CONF_DIR : 应用配置目录（本插件数据量小且含私钥，仍放在 /etc/harmonypush/configs）
#   ISTORE_DONT_START : 非空表示只装不启动
[ -z "$ISTORE_CONF_DIR" ] && exit 1

ENABLED=1
if [ -n "$ISTORE_DONT_START" ]; then
	ENABLED=0
fi

mkdir -p /etc/harmonypush/configs || exit 1
chmod 700 /etc/harmonypush /etc/harmonypush/configs 2>/dev/null
[ -f /etc/harmonypush/configs/service-account-private.pem ] && chmod 600 /etc/harmonypush/configs/service-account-private.pem
[ -f /etc/harmonypush/configs/devices.json ] && chmod 600 /etc/harmonypush/configs/devices.json

uci -q batch <<-EOF >/dev/null || exit 1
	set harmonypush.main.enabled=$ENABLED
	set harmonypush.main.datadir='/etc/harmonypush/configs'
	commit harmonypush
EOF

/etc/init.d/harmonypush restart || true
