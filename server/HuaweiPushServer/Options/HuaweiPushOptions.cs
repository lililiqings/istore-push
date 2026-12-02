namespace HuaweiPushServer.Options;

/// <summary>
/// 推送服务配置项（对应 appsettings.json 的 HuaweiPush 节点，也可用环境变量覆盖：
/// HuaweiPush__ClientId / HuaweiPush__ClientSecret / HuaweiPush__ProjectId ...）
/// </summary>
public sealed class HuaweiPushOptions
{
    /// <summary>AGC「项目设置 → 常规」里的 OAuth 2.0 客户端 ID（Client ID）。
    /// V3 推送已改用服务账号 JWT 鉴权，这两项仅留作兼容/排查，不再参与签名</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>与 ClientId 配对的客户端密钥（Client Secret）</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>服务账号密钥 ID（AGC 凭证页「密钥 ID」列，JWT Header 的 kid）</summary>
    public string ServiceAccountKeyId { get; set; } = string.Empty;

    /// <summary>服务账号 ID（private.json 里的 sub_account，JWT Payload 的 iss）</summary>
    public string SubAccount { get; set; } = string.Empty;

    /// <summary>服务账号私钥 PEM 文件路径（容器内建议 /data/service-account-private.pem）</summary>
    public string ServiceAccountKeyPath { get; set; } = "data/service-account-private.pem";

    /// <summary>AGC「项目设置 → 常规」里的项目 ID（Project ID），V3 接口 URL 必须用它</summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>OAuth 取 token 的地址（一般不用改）</summary>
    public string OAuthUrl { get; set; } = "https://oauth-login.cloud.huawei.com/oauth2/v3/token";

    /// <summary>V3 推送接口地址模板，{0} 占位 ProjectId</summary>
    public string PushUrlTemplate { get; set; } = "https://push-api.cloud.huawei.com/v3/{0}/messages:send";

    /// <summary>默认消息分类。MARKETING=资讯营销类（无需申请权益，但每日每设备仅 2~5 条）；
    /// 服务与通讯类（DEVICE_REMINDER / WORK / IM / MAIL …）需在 AGC 申请自分类权益</summary>
    public string DefaultCategory { get; set; } = "DEVICE_REMINDER";

    /// <summary>默认离线缓存时长（秒），设备离线时消息最多缓存这么久</summary>
    public int DefaultTtlSeconds { get; set; } = 86400;

    /// <summary>是否按「测试消息」发送。测试消息每项目每日上限 1000 条，自用足够，且不受分类频控影响</summary>
    public bool UseTestMessage { get; set; } = true;

    /// <summary>本机调用口令。非空时，调用 /api/* 必须带请求头 X-Api-Key 且值一致</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>设备 Token 注册表落盘路径（容器内建议 /data/devices.json）</summary>
    public string DeviceStorePath { get; set; } = "data/devices.json";

    /// <summary>测试网页的访问账号。和 WebPassword 同时非空才启用 HTTP Basic 认证，留空则网页可直接打开</summary>
    public string WebUser { get; set; } = string.Empty;

    /// <summary>测试网页的访问密码（与 WebUser 配对）</summary>
    public string WebPassword { get; set; } = string.Empty;
}
