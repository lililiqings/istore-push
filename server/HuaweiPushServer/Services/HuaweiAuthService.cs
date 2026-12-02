using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HuaweiPushServer.Options;
using Microsoft.Extensions.Logging;

namespace HuaweiPushServer.Services;

/// <summary>
/// 华为「服务账号」鉴权：本地用私钥签一个 PS256 的 JWT，直接当 Bearer Token 用。
///
/// 为什么不是 OAuth client_credentials：
///   Push Kit 的 V3 接口（/v3/{projectId}/messages:send）只认服务账号 JWT，
///   用 ClientID/ClientSecret 换来的 access_token 会被拒：
///   80200001 Authentication Error. JWT validation failed
///
/// JWT 结构（三部分用 . 连接）：
///   Header  {"kid":"&lt;key_id&gt;","typ":"JWT","alg":"PS256"}
///   Payload {"aud":"https://oauth-login.cloud.huawei.com/oauth2/v3/token",
///            "iss":"&lt;sub_account&gt;","iat":&lt;签发秒&gt;,"exp":&lt;iat+3600&gt;}
///   Signature = RSA-PSS(SHA256) 签名，密钥为服务账号私钥
///
/// 私钥文件：AGC「凭证 → 项目级凭证 → 服务账号凭证」创建时上传的公钥对应的私钥（PEM，PKCS#8）。
/// </summary>
public sealed class HuaweiAuthService
{
    private readonly HuaweiPushOptions _options;
    private readonly ILogger<HuaweiAuthService> _logger;

    // 并发保护：多个推送同时发现 JWT 快过期时，只让一个去重新签名
    private readonly SemaphoreSlim _lock = new(1, 1);

    // 私钥只需读一次，进程内常驻
    private RSA? _rsa;

    private string _jwt = string.Empty;
    private DateTimeOffset _expireAt = DateTimeOffset.MinValue;

    public HuaweiAuthService(HuaweiPushOptions options, ILogger<HuaweiAuthService> logger)
    {
        _options = options;
        _logger = logger;
    }

    /// <summary>配置是否完整（key_id / sub_account / 私钥文件 任一缺失都签不出 JWT）</summary>
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.ServiceAccountKeyId) &&
        !string.IsNullOrWhiteSpace(_options.SubAccount) &&
        !string.IsNullOrWhiteSpace(_options.ProjectId) &&
        File.Exists(_options.ServiceAccountKeyPath);

    /// <summary>取一个可用的 JWT（作为 Authorization: Bearer 使用），临近过期自动重签</summary>
    public async Task<string> GetAccessTokenAsync(CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "华为推送配置不完整：需要 ServiceAccountKeyId / SubAccount / ProjectId / 私钥文件");
        }

        if (!string.IsNullOrEmpty(_jwt) && DateTimeOffset.UtcNow < _expireAt.AddMinutes(-5))
        {
            return _jwt;
        }

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!string.IsNullOrEmpty(_jwt) && DateTimeOffset.UtcNow < _expireAt.AddMinutes(-5))
            {
                return _jwt;
            }

            var now = DateTimeOffset.UtcNow;
            var iat = now.ToUnixTimeSeconds();
            var exp = iat + 3600; // 华为要求 exp 比 iat 晚 3600 秒

            // 1. Header
            var header = new Dictionary<string, object>
            {
                ["kid"] = _options.ServiceAccountKeyId,
                ["typ"] = "JWT",
                ["alg"] = "PS256"
            };

            // 2. Payload
            var payload = new Dictionary<string, object>
            {
                ["aud"] = _options.OAuthUrl,
                ["iss"] = _options.SubAccount,
                ["iat"] = iat,
                ["exp"] = exp
            };

            var signingInput = Base64Url(JsonSerializer.SerializeToUtf8Bytes(header))
                               + "."
                               + Base64Url(JsonSerializer.SerializeToUtf8Bytes(payload));

            // 3. Signature：PS256 = RSA-PSS + SHA256（盐长度取哈希长度 32，.NET 默认即此）
            var rsa = EnsureKey();
            var signature = rsa.SignData(
                Encoding.ASCII.GetBytes(signingInput),
                HashAlgorithmName.SHA256,
                RSASignaturePadding.Pss);

            _jwt = signingInput + "." + Base64Url(signature);
            _expireAt = DateTimeOffset.FromUnixTimeSeconds(exp);
            _logger.LogInformation("华为服务账号 JWT 已生成，有效期至 {Expire:u}", _expireAt);
            return _jwt;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>懒加载 PEM 私钥（PKCS#8，带 BEGIN PRIVATE KEY 头）</summary>
    private RSA EnsureKey()
    {
        if (_rsa is not null)
        {
            return _rsa;
        }

        var pem = File.ReadAllText(_options.ServiceAccountKeyPath);
        var rsa = RSA.Create();
        rsa.ImportFromPem(pem);
        _rsa = rsa;
        return _rsa;
    }

    /// <summary>JWT 要求 base64url：去掉 =，+ / 换成 - _</summary>
    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
