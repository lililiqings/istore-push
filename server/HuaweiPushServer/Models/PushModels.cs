namespace HuaweiPushServer.Models;

/// <summary>手机端上报的推送 Token 记录</summary>
public sealed class DeviceRecord
{
    /// <summary>Push Token 本体（由鸿蒙端 pushService.getToken() 获取）</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>设备别名，便于人眼区分（如 "我的Mate60"）</summary>
    public string Alias { get; set; } = string.Empty;

    /// <summary>首次注册时间（UTC）</summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>最后一次心跳/更新时间（UTC）</summary>
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>设备注册请求体</summary>
public sealed class RegisterDeviceRequest
{
    public string Token { get; set; } = string.Empty;
    public string Alias { get; set; } = string.Empty;
}

/// <summary>推送请求体（本地业务调用）</summary>
public sealed class PushRequest
{
    /// <summary>通知标题</summary>
    public string Title { get; set; } = "家里来电";

    /// <summary>通知正文</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>消息分类，留空用配置里的默认值</summary>
    public string? Category { get; set; }

    /// <summary>点击通知后带给应用的附加数据</summary>
    public Dictionary<string, string>? Data { get; set; }

    /// <summary>指定目标 Token；留空则推给所有已注册设备</summary>
    public List<string>? Tokens { get; set; }

    /// <summary>是否覆盖旧通知（相同 notifyId 会覆盖，0~2147483647），null 表示每条独立</summary>
    public int? NotifyId { get; set; }

    /// <summary>是否按测试消息发送，null 用配置默认值</summary>
    public bool? TestMessage { get; set; }
}

/// <summary>推送结果</summary>
public sealed class PushResult
{
    public bool Success { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? RequestId { get; init; }
    public int TokenCount { get; init; }

    public static PushResult Ok(string code, string message, string? requestId, int tokenCount) => new()
    {
        Success = true, Code = code, Message = message, RequestId = requestId, TokenCount = tokenCount
    };

    public static PushResult Fail(string code, string message) => new()
    {
        Success = false, Code = code, Message = message
    };
}
