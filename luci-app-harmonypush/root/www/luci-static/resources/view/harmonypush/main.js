'use strict';
'require view';
'require form';
'require fs';
'require uci';
'require ui';
'require poll';

// ============================================================
//  鸿蒙推送服务（harmonypush）LuCI 配置页
//  形态对齐 DDNS-GO：顶部运行状态 + 「打开WEB界面」按钮，下面表单 + 保存并应用
//  服务本体是 Docker 容器，这里只改 UCI，然后由 /etc/init.d/harmonypush 重建容器
// ============================================================

var DOCKER = '/usr/bin/docker';
var NAME   = 'harmonypush';   // 容器名，同时也是 UCI 配置名

// 查询容器是否在跑
function checkRunning() {
	return fs.exec(DOCKER, [ 'inspect', '-f', '{{.State.Running}}', NAME ]).then(function(res) {
		return res.code === 0 && String(res.stdout || '').trim() === 'true';
	}).catch(function() {
		return false;
	});
}

// 顶部状态行
function statusHtml(running, port) {
	var html = running
		? '<em><span style="color:green">✓ <strong>鸿蒙推送服务 运行中</strong></span></em>'
		: '<em><span style="color:red">✗ <strong>鸿蒙推送服务 未运行</strong></span></em>';

	if (running && port) {
		var url = window.location.protocol + '//' + window.location.hostname + ':' + port + '/';
		html += '&#160;<a class="btn cbi-button cbi-button-apply" href="' + url +
			'" target="_blank" rel="noopener">打开WEB界面</a>';
	}

	return html;
}

return view.extend({
	load: function() {
		return uci.load('harmonypush');
	},

	render: function() {
		var port = String(uci.get('harmonypush', 'main', 'port') || '8090').replace(/[^0-9]/g, '') || '8090';

		// ---------- 状态栏 ----------
		var statusEl = E('p', { 'id': 'harmonypush_status' }, '<span class="spinning"></span> 正在检查运行状态…');

		poll.add(function() {
			return checkRunning().then(function(running) {
				statusEl.innerHTML = statusHtml(running, port);
			});
		}, 5);

		// ---------- 表单 ----------
		var m = new form.Map('harmonypush', '鸿蒙推送服务',
			'把手机来电、告警等事件推送到华为手机。服务以 Docker 容器（' + NAME + '）运行，' +
			'修改端口 / 账号 / 口令后点“保存并应用”会自动重建容器生效。');

		var s = m.section(form.NamedSection, 'main', 'harmonypush');

		var o = s.option(form.Flag, 'enabled', '启用',
			'取消勾选后服务停止，开机也不会自启');
		o.default = '1';
		o.rmempty = false;

		o = s.option(form.Value, 'port', '监听端口',
			'网页与 API 的访问端口，改完自动重建容器');
		o.default = '8090';
		o.datatype = 'port';
		o.placeholder = '8090';
		o.rmempty = false;

		o = s.option(form.Value, 'web_user', '网页登录账号',
			'打开 WEB 界面时用的账号。账号和密码都填了才开启登录校验，留空则局域网内直接打开');
		o.placeholder = '留空 = 不需要登录';
		o.rmempty = true;

		o = s.option(form.Value, 'web_password', '网页登录密码',
			'只对 WEB 界面（浏览器）生效，和下面的“调用口令”是两回事');
		o.password = true;
		o.placeholder = '留空 = 不需要密码';
		o.rmempty = true;

		o = s.option(form.Value, 'api_key', '调用口令（X-Api-Key）',
			'给脚本 / Asterisk 调 /api/* 用的口令，和网页登录密码无关。' +
			'初值是部署时随机生成的 16 位字符串（存在 /etc/config/harmonypush 的 api_key），' +
			'WEB 界面里不用填，页面会自动带一次性令牌。');
		o.password = true;
		o.placeholder = '例如 a1b2c3d4e5f60718';
		o.rmempty = true;

		o = s.option(form.ListValue, 'category', '消息分类',
			'DEVICE_REMINDER 等服务与通讯类需在 AGC 申请自分类权益；MARKETING 免申请但有每日条数限制');
		o.value('DEVICE_REMINDER', 'DEVICE_REMINDER（设备提醒，默认）');
		o.value('WORK', 'WORK（工作提醒）');
		o.value('IM', 'IM（即时消息）');
		o.value('MARKETING', 'MARKETING（营销，免申请但有频控）');
		o.default = 'DEVICE_REMINDER';
		o.rmempty = false;

		o = s.option(form.Flag, 'test_message', '按测试消息发送',
			'测试消息不受分类频控影响，每项目每天上限 1000 条，自用足够');
		o.default = '1';
		o.rmempty = false;

		// ---------- 以下为高级参数 ----------
		o = s.option(form.Value, 'project_id', 'Project ID（AGC 项目）',
			'高级：AGC 项目设置里的项目 ID，推送接口 URL 必须用到');
		o.placeholder = 'AGC 项目设置里的项目 ID';

		o = s.option(form.Value, 'key_id', '服务账号密钥 ID',
			'高级：AGC 凭证页的密钥 ID，JWT Header 的 kid');
		o.placeholder = 'private.json 里的 key_id';

		o = s.option(form.Value, 'sub_account', '服务账号 ID',
			'高级：private.json 里的 sub_account，JWT Payload 的 iss');
		o.placeholder = 'private.json 里的 sub_account';

		o = s.option(form.Value, 'image', '容器镜像',
			'高级：一般不用改。镜像不存在时会尝试用数据目录里的 Dockerfile 就地构建');
		o.default = 'harmonypush:2.1';
		o.rmempty = false;

		o = s.option(form.Value, 'datadir', '数据目录（挂载到容器 /data）',
			'高级：存放 devices.json 与 service-account-private.pem，重建容器不丢数据');
		o.default = '/etc/harmonypush/configs';
		o.rmempty = false;

		// ---------- 渲染并把状态栏插到最上面 ----------
		return m.render().then(function(node) {
			var bar = E('div', { 'class': 'cbi-section', 'id': 'harmonypush_bar' }, [
				statusEl,
				E('div', { 'style': 'text-align:right;font-style:italic;' }, [
					E('span', {}, '© harmonypush 本地插件')
				])
			]);

			node.insertBefore(bar, node.firstChild);
			return node;
		});
	}
});
