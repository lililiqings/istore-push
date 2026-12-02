using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using HuaweiPushServer.Models;
using HuaweiPushServer.Options;
using Microsoft.Extensions.Logging;

namespace HuaweiPushServer.Services;

/// <summary>
/// 调用华为推送 V3 接口下发通知消息。
/// 纯血鸿蒙（HarmonyOS NEXT / 5.x / 26.x）必须走 V3：
///   POST https://push-api.cloud.huawei.com/v3/{projectId}/messages:send
///   Header: Authorization: Bearer {accessToken}、push-type: 0
/// 注意：V1/V2 只服务 HarmonyOS 3.x/4.x，用错版本会直接推不出去。
/// </summary>
public sealed class HuaweiPushService
{
    private readonly HuaweiPushOptions _options;
    private readonly HuaweiAuthService _auth;
    private readonly ILogger<HuaweiPushService> _logger;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public HuaweiPushService(HuaweiPushOptions options, HuaweiAuthService auth, ILogger<HuaweiPushService> logger)
    {
        _options = options;
        _auth = auth;
        _logger = logger;
    }

    /// <summary>
    /// 发送一条通知栏消息
    /// </summary>
    /// <param name="request">业务侧推送请求</param>
    /// <param name="targetTokens">目标设备 Token 列表（最多 1000 个）</param>
    public async Task<PushResult> SendAsync(PushRequest request, IReadOnlyList<string> targetTokens, CancellationToken ct = default)
    {
        if (targetTokens.Count == 0)
        {
            return PushResult.Fail("NO_TARGET", "没有可用设备 Token，先在手机端注册");
        }

        // 1. 取鉴权 token
        string accessToken;
        try
        {
            accessToken = await _auth.GetAccessTokenAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取华为鉴权失败");
            return PushResult.Fail("AUTH_FAILED", ex.Message);
        }

        // 2. 组装 V3 请求体
        var payload = BuildPayload(request, targetTokens);
        var url = string.Format(_options.PushUrlTemplate, _options.ProjectId);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        // push-type=0 表示通知栏消息（普通通知）
        httpRequest.Headers.TryAddWithoutValidation("push-type", "0");
        httpRequest.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        // 3. 发送并解析
        using var resp = await Http.SendAsync(httpRequest, ct).ConfigureAwait(false);
        var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogWarning("推送 HTTP 失败 {Status}: {Body}", (int)resp.StatusCode, body);
            return PushResult.Fail($"HTTP_{(int)resp.StatusCode}", body);
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var code = root.TryGetProperty("code", out var c) ? c.GetString() ?? "" : "";
            var msg = root.TryGetProperty("msg", out var m) ? m.GetString() ?? "" : "";
            var requestId = root.TryGetProperty("requestId", out var r) ? r.GetString() : null;

            // 80000000 为成功
            var success = code == "80000000";
            if (!success)
            {
                _logger.LogWarning("推送被拒 code={Code} msg={Msg}", code, msg);
                return PushResult.Fail(code, msg);
            }

            _logger.LogInformation("推送成功 requestId={RequestId} tokens={Count}", requestId, targetTokens.Count);
            return PushResult.Ok(code, msg, requestId, targetTokens.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "推送响应解析失败: {Body}", body);
            return PushResult.Fail("PARSE_FAILED", body);
        }
    }

    /// <summary>
    /// 拼接 V3 请求 JSON（保持字段名与华为文档一致，不要改成驼峰）
    /// </summary>
    /// <param name="request">业务推送请求</param>
    /// <param name="targetTokens">本次实际下发的目标 Token</param>
    private string BuildPayload(PushRequest request, IReadOnlyList<string> targetTokens)
    {
        var notification = new Dictionary<string, object?>
        {
            ["category"] = string.IsNullOrWhiteSpace(request.Category) ? _options.DefaultCategory : request.Category,
            ["title"] = request.Title,
            ["body"] = request.Body,
            // actionType=0：点击通知直接打开应用首页
            ["clickAction"] = new Dictionary<string, object?> { ["actionType"] = 0 },
            // 应用在前台时是否也弹通知
            ["foregroundShow"] = true
        };

        // 点击通知时要带给应用的业务数据
        if (request.Data is { Count: > 0 })
        {
            notification["data"] = request.Data;
        }

        // 相同 notifyId 的新通知会覆盖旧通知，适合「来电提醒」这种同一类消息
        if (request.NotifyId.HasValue)
        {
            notification["notifyId"] = request.NotifyId.Value;
        }

        var root = new Dictionary<string, object?>
        {
            ["payload"] = new Dictionary<string, object?> { ["notification"] = notification },
            ["target"] = new Dictionary<string, object?> { ["token"] = targetTokens },
            ["pushOptions"] = new Dictionary<string, object?>
            {
                ["testMessage"] = request.TestMessage ?? _options.UseTestMessage,
                ["ttl"] = _options.DefaultTtlSeconds
            }
        };

        return JsonSerializer.Serialize(root);
    }
}
