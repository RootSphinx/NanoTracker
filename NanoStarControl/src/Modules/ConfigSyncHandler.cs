using System.Text.Json;
using NanoStarControl.Interfaces;
using NanoStarControl.Services;

namespace NanoStarControl.Modules;

// 处理服务器下发的 UPDATE_CONFIG 指令，将配置写入本地 AppConfig
public class ConfigSyncHandler : IActionHandler
{
    private readonly AppConfig _appConfig;

    public ConfigSyncHandler(AppConfig appConfig)
    {
        _appConfig = appConfig;
    }

    public string ActionName => "UPDATE_CONFIG";

    public Task<object?> ExecuteAsync(string requestId, JsonElement requestData)
    {
        try
        {
            if (!requestData.TryGetProperty("data", out var dataElement) ||
                dataElement.ValueKind != JsonValueKind.Object)
            {
                return Task.FromResult<object?>(new
                {
                    action = "CONFIG_ACK",
                    request_id = requestId,
                    success = false,
                    error = "Missing or invalid 'data' field"
                });
            }

            // 逐一安全写入：字段不存在或类型不匹配则跳过，不中断整体
            if (dataElement.TryGetProperty("is_tracking_enabled", out var isEnabled) &&
                isEnabled.ValueKind == JsonValueKind.True || isEnabled.ValueKind == JsonValueKind.False)
            {
                _appConfig.IsTrackingEnabled = isEnabled.GetBoolean();
            }

            if (dataElement.TryGetProperty("distance_threshold", out var threshold) &&
                threshold.ValueKind == JsonValueKind.Number)
            {
                _appConfig.DistanceThreshold = threshold.GetDouble();
            }

            return Task.FromResult<object?>(new
            {
                action = "CONFIG_ACK",
                request_id = requestId,
                success = true,
                applied_config = new
                {
                    is_tracking_enabled = _appConfig.IsTrackingEnabled,
                    distance_threshold = _appConfig.DistanceThreshold
                }
            });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object?>(new
            {
                action = "CONFIG_ACK",
                request_id = requestId,
                success = false,
                error = ex.Message
            });
        }
    }
}
