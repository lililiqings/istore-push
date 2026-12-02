using System.Text.Json;
using HuaweiPushServer.Models;
using Microsoft.Extensions.Logging;

namespace HuaweiPushServer.Services;

/// <summary>
/// 设备 Token 注册表：JSON 文件落盘 + 进程内缓存。
/// 用单文件而不是数据库，是因为软路由上越简单越不容易坏；设备数量也就个位数。
/// </summary>
public sealed class DeviceRegistry
{
    private readonly string _filePath;
    private readonly ILogger<DeviceRegistry> _logger;
    private readonly object _sync = new();
    private readonly Dictionary<string, DeviceRecord> _cache = new(StringComparer.Ordinal);

    public DeviceRegistry(string filePath, ILogger<DeviceRegistry> logger)
    {
        _filePath = filePath;
        _logger = logger;
        Load();
    }

    /// <summary>读取磁盘上的注册表</summary>
    private void Load()
    {
        try
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (!File.Exists(_filePath))
            {
                return;
            }

            var json = File.ReadAllText(_filePath);
            var list = JsonSerializer.Deserialize<List<DeviceRecord>>(json) ?? new List<DeviceRecord>();
            lock (_sync)
            {
                _cache.Clear();
                foreach (var item in list)
                {
                    if (!string.IsNullOrWhiteSpace(item.Token))
                    {
                        _cache[item.Token] = item;
                    }
                }
            }

            _logger.LogInformation("已加载 {Count} 个设备 Token", _cache.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "加载设备注册表失败，将以空表启动");
        }
    }

    /// <summary>写回磁盘（先写临时文件再替换，避免断电写坏）</summary>
    private void Save()
    {
        try
        {
            List<DeviceRecord> snapshot;
            lock (_sync)
            {
                snapshot = _cache.Values.OrderByDescending(x => x.UpdatedAt).ToList();
            }

            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
            var tmp = _filePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _filePath, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存设备注册表失败");
        }
    }

    /// <summary>新增或更新一个设备 Token</summary>
    public DeviceRecord AddOrUpdate(string token, string alias)
    {
        lock (_sync)
        {
            if (_cache.TryGetValue(token, out var exist))
            {
                exist.Alias = string.IsNullOrWhiteSpace(alias) ? exist.Alias : alias;
                exist.UpdatedAt = DateTimeOffset.UtcNow;
            }
            else
            {
                exist = new DeviceRecord
                {
                    Token = token,
                    Alias = alias,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                _cache[token] = exist;
            }

            Save();
            return exist;
        }
    }

    /// <summary>删除一个设备 Token</summary>
    public bool Remove(string token)
    {
        lock (_sync)
        {
            var removed = _cache.Remove(token);
            if (removed)
            {
                Save();
            }
            return removed;
        }
    }

    /// <summary>列出全部设备</summary>
    public IReadOnlyList<DeviceRecord> List()
    {
        lock (_sync)
        {
            return _cache.Values.OrderByDescending(x => x.UpdatedAt).ToList();
        }
    }

    /// <summary>只取 Token 字符串列表</summary>
    public IReadOnlyList<string> ListTokens()
    {
        lock (_sync)
        {
            return _cache.Keys.ToList();
        }
    }
}
