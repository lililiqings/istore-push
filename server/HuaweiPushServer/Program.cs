using System.Text.Json;
using HuaweiPushServer.Models;
using HuaweiPushServer.Options;
using HuaweiPushServer.Services;

// ============================================================
//  家里软路由 → 华为 Push Kit 直推服务
//  职责：接收内网事件（来电 / 告警 / DDNS 变化）→ 调华为 V3 接口 → 手机系统通知
//  说明：业务逻辑全部放在 Services 里，这里只做 HTTP 接口编排，方便以后换 UI/换宿主
// ============================================================

var builder = WebApplication.CreateBuilder(args);

// ---------- 1. 读配置 ----------
var pushOptions = builder.Configuration.GetSection("HuaweiPush").Get<HuaweiPushOptions>() ?? new HuaweiPushOptions();
builder.Services.AddSingleton(pushOptions);

// ---------- 2. 注册业务服务（单例，不依赖任何 UI）----------
builder.Services.AddSingleton(sp =>
    new DeviceRegistry(pushOptions.DeviceStorePath, sp.GetRequiredService<ILogger<DeviceRegistry>>()));
builder.Services.AddSingleton(sp =>
    new HuaweiAuthService(pushOptions, sp.GetRequiredService<ILogger<HuaweiAuthService>>()));
builder.Services.AddSingleton(sp =>
    new HuaweiPushService(pushOptions, sp.GetRequiredService<HuaweiAuthService>(),
        sp.GetRequiredService<ILogger<HuaweiPushService>>()));

var app = builder.Build();

// ---------- 3. 简单口令校验 ----------
// 配置了 ApiKey 就要求请求头 X-Api-Key 一致；没配置则只在局域网内裸奔（建议一定要配）
// 例外：本机测试页拿到的「一次性页面令牌」（X-Page-Token，30 分钟有效）也放行，
//       这样网页上不用再让用户手填长期口令，口令只保留在 LuCI 一处
var pageTokens = new System.Collections.Concurrent.ConcurrentDictionary<string, DateTime>();

bool PageTokenValid(HttpContext ctx)
{
    var token = ctx.Request.Headers["X-Page-Token"].ToString();
    if (string.IsNullOrEmpty(token) || !pageTokens.TryGetValue(token, out var expireAt))
    {
        return false;
    }
    if (expireAt <= DateTime.UtcNow)
    {
        pageTokens.TryRemove(token, out _);
        return false;
    }
    return true;
}

string IssuePageToken()
{
    // 顺手清掉过期令牌，避免字典无限增长
    foreach (var kv in pageTokens)
    {
        if (kv.Value <= DateTime.UtcNow)
        {
            pageTokens.TryRemove(kv.Key, out _);
        }
    }

    var token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    pageTokens[token] = DateTime.UtcNow.AddMinutes(30);
    return token;
}

bool Authorized(HttpContext ctx)
{
    if (string.IsNullOrWhiteSpace(pushOptions.ApiKey))
    {
        return true;
    }
    if (ctx.Request.Headers.TryGetValue("X-Api-Key", out var key) && key == pushOptions.ApiKey)
    {
        return true;
    }
    return PageTokenValid(ctx);
}

// ---------- 4. 健康检查 ----------
app.MapGet("/health", (HuaweiAuthService auth, DeviceRegistry registry) => Results.Json(new
{
    status = "ok",
    configured = auth.IsConfigured,
    deviceCount = registry.List().Count,
    category = pushOptions.DefaultCategory,
    testMessage = pushOptions.UseTestMessage
}));

// ---------- 5. 设备注册（手机端调用）----------
app.MapPost("/api/device/register", (HttpContext ctx, RegisterDeviceRequest req, DeviceRegistry registry) =>
{
    if (!Authorized(ctx)) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(req.Token)) return Results.BadRequest(new { error = "token 不能为空" });

    var record = registry.AddOrUpdate(req.Token.Trim(), req.Alias ?? string.Empty);
    return Results.Json(new { ok = true, count = registry.List().Count, alias = record.Alias });
});

app.MapGet("/api/device", (HttpContext ctx, DeviceRegistry registry) =>
{
    if (!Authorized(ctx)) return Results.Unauthorized();
    return Results.Json(registry.List().Select(d => new
    {
        d.Alias,
        // Token 太长，接口里只回显前后各 6 位，避免日志/截屏泄露
        token = d.Token.Length > 16 ? $"{d.Token[..6]}...{d.Token[^6..]}" : d.Token,
        createdAt = d.CreatedAt.ToLocalTime(),
        updatedAt = d.UpdatedAt.ToLocalTime()
    }));
});

app.MapDelete("/api/device/{token}", (HttpContext ctx, string token, DeviceRegistry registry) =>
{
    if (!Authorized(ctx)) return Results.Unauthorized();
    return Results.Json(new { ok = registry.Remove(token) });
});

// ---------- 6. 通用推送 ----------
app.MapPost("/api/push", async (HttpContext ctx, PushRequest req, DeviceRegistry registry, HuaweiPushService sender) =>
{
    if (!Authorized(ctx)) return Results.Unauthorized();

    // 未指定 Token 就推给全部已注册设备
    var targets = req.Tokens is { Count: > 0 } ? req.Tokens : registry.ListTokens().ToList();
    var result = await sender.SendAsync(req, targets, ctx.RequestAborted);
    return Results.Json(result);
});

// ---------- 7. 来电提醒专用接口（给 Asterisk 拨号计划直接 curl 调用）----------
app.MapPost("/api/event/call", async (HttpContext ctx, CallEventRequest req, DeviceRegistry registry, HuaweiPushService sender) =>
{
    if (!Authorized(ctx)) return Results.Unauthorized();

    var pushRequest = new PushRequest
    {
        Title = string.IsNullOrWhiteSpace(req.Name) ? "家里来电" : $"来电：{req.Name}",
        Body = $"号码 {req.Number} 已接入 AI 应答",
        Category = string.Empty, // 用配置里的默认分类
        Data = new Dictionary<string, string>
        {
            ["type"] = "incoming_call",
            ["number"] = req.Number
        },
        // 同一类来电提醒复用 notifyId，新来电会覆盖旧通知，不会刷屏
        NotifyId = 1001
    };

    var result = await sender.SendAsync(pushRequest, registry.ListTokens().ToList(), ctx.RequestAborted);
    return Results.Json(result);
});

// ---------- 8. 浏览器测试页（局域网内直接访问 http://路由IP:8090/）----------
// 配了 WebUser + WebPassword 就走 HTTP Basic 认证，两个都留空则不校验（局域网直连）
// 页面每次打开都会带一个 30 分钟有效的一次性令牌，网页里不再需要手填 X-Api-Key
app.MapGet("/", (HttpContext ctx) => WebAuthorized(ctx)
    ? Results.Content(TestPage.Replace("__PAGE_TOKEN__", IssuePageToken()), "text/html; charset=utf-8")
    : Challenge(ctx));

app.Run();

// ---------- 9. 网页账号密码校验 ----------
bool WebAuthorized(HttpContext ctx)
{
    if (string.IsNullOrWhiteSpace(pushOptions.WebUser) || string.IsNullOrEmpty(pushOptions.WebPassword))
    {
        return true;
    }

    var header = ctx.Request.Headers.Authorization.ToString();
    if (!header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    string decoded;
    try
    {
        decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(header[6..].Trim()));
    }
    catch
    {
        return false;
    }

    var idx = decoded.IndexOf(':');
    if (idx < 0)
    {
        return false;
    }

    // 定长比较，避免时序侧信道
    return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
               System.Text.Encoding.UTF8.GetBytes(decoded[..idx]),
               System.Text.Encoding.UTF8.GetBytes(pushOptions.WebUser))
           & System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
               System.Text.Encoding.UTF8.GetBytes(decoded[(idx + 1)..]),
               System.Text.Encoding.UTF8.GetBytes(pushOptions.WebPassword));
}

// 401 + 浏览器弹登录框（realm 用 ASCII，中文会乱码）
IResult Challenge(HttpContext ctx)
{
    ctx.Response.Headers.WWWAuthenticate = "Basic realm=\"harmonypush\"";
    return Results.Text("需要登录", "text/plain; charset=utf-8", statusCode: 401);
}

/// <summary>来电事件请求体</summary>
public sealed class CallEventRequest
{
    /// <summary>来电号码</summary>
    public string Number { get; set; } = string.Empty;

    /// <summary>通讯录备注名，可空</summary>
    public string Name { get; set; } = string.Empty;
}

/// <summary>极简测试页面，方便不用命令行也能验证推送是否通</summary>
partial class Program
{
    private static readonly string TestPage = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>鸿蒙推送测试</title>
<style>
  body{font-family:system-ui,-apple-system,"HarmonyOS Sans",sans-serif;background:#f5f6f8;margin:0;padding:24px;color:#1a1a1a}
  .card{max-width:520px;margin:0 auto;background:#fff;border-radius:16px;padding:20px;box-shadow:0 2px 12px rgba(0,0,0,.06)}
  h1{font-size:18px;margin:0 0 4px}
  p.sub{color:#888;font-size:13px;margin:0 0 18px}
  label{display:block;font-size:13px;color:#555;margin:12px 0 6px}
  input{width:100%;box-sizing:border-box;padding:10px 12px;border:1px solid #e2e4e8;border-radius:10px;font-size:14px;outline:none}
  input:focus{border-color:#0a59f7}
  button{width:100%;margin-top:18px;padding:12px;border:0;border-radius:10px;background:#0a59f7;color:#fff;font-size:15px;font-weight:600}
  button:disabled{background:#a9c4fb}
  pre{margin-top:16px;background:#0f1115;color:#9be89b;padding:12px;border-radius:10px;font-size:12px;overflow:auto;white-space:pre-wrap;min-height:40px}
</style>
</head>
<body>
<div class="card">
  <h1>鸿蒙推送测试</h1>
  <p class="sub">直接调本机 /api/push 发一条华为系统通知</p>
  <label>标题</label><input id="title" value="软路由测试">
  <label>内容</label><input id="body" value="这条消息来自 iStoreOS">
  <p class="sub" style="margin:14px 0 0">口令已自动随页面下发（30 分钟有效），这里不用再填 API Key。</p>
  <button id="send" onclick="send()">发送</button>
  <pre id="out">等待发送…</pre>
</div>
<script>
async function send(){
  const btn=document.getElementById('send'), out=document.getElementById('out');
  btn.disabled=true; out.textContent='发送中…';
  try{
    const r=await fetch('/api/push',{method:'POST',
      headers:{'Content-Type':'application/json','X-Page-Token':'__PAGE_TOKEN__'},
      body:JSON.stringify({title:document.getElementById('title').value,body:document.getElementById('body').value})});
    out.textContent=JSON.stringify(await r.json(),null,2);
  }catch(e){out.textContent='请求失败：'+e;}
  btn.disabled=false;
}
</script>
</body>
</html>
""";
}
