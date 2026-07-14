using System.Text.Json;
using CommunityToolkit.Mvvm.Messaging;
using NanoStarControl.Interfaces;
using NanoStarControl.Messages;
using NanoStarControl.Services;

namespace NanoStarControl.Modules;

// 接收服务端返回的 UPDATE_CONFIG，写入本地并广播通知 UI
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

            if (dataElement.TryGetProperty("is_tracking_enabled", out var isEnabled) &&
                (isEnabled.ValueKind == JsonValueKind.True || isEnabled.ValueKind == JsonValueKind.False))
            {
                _appConfig.IsTrackingEnabled = isEnabled.GetBoolean();
            }

            if (dataElement.TryGetProperty("distance_threshold", out var threshold) &&
                threshold.ValueKind == JsonValueKind.Number)
            {
                _appConfig.DistanceThreshold = threshold.GetDouble();
            }

            // 新增字段
            if (dataElement.TryGetProperty("show_total_visitors", out var showTotal) &&
                (showTotal.ValueKind == JsonValueKind.True || showTotal.ValueKind == JsonValueKind.False))
            {
                _appConfig.ShowTotalVisitors = showTotal.GetBoolean();
            }

            if (dataElement.TryGetProperty("total_visitors", out var totalVis) &&
                totalVis.ValueKind == JsonValueKind.Number)
            {
                _appConfig.TotalVisitors = totalVis.GetInt32();
            }

            if (dataElement.TryGetProperty("show_past_comments", out var showPast) &&
                (showPast.ValueKind == JsonValueKind.True || showPast.ValueKind == JsonValueKind.False))
            {
                _appConfig.ShowPastComments = showPast.GetBoolean();
            }

            if (dataElement.TryGetProperty("show_all_history", out var showAll) &&
                (showAll.ValueKind == JsonValueKind.True || showAll.ValueKind == JsonValueKind.False))
            {
                _appConfig.ShowAllHistory = showAll.GetBoolean();
            }

            // 记录更新时间戳，供后续 REQUEST_SYNC_CONFIG 使用
            _appConfig.ConfigLastModified = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // 广播：通知 TrackingViewModel 等监听者刷新显示
            WeakReferenceMessenger.Default.Send(new ConfigUpdatedMessage());

            return Task.FromResult<object?>(new
            {
                action = "CONFIG_ACK",
                request_id = requestId,
                success = true,
                applied_config = new
                {
                    is_tracking_enabled = _appConfig.IsTrackingEnabled,
                    distance_threshold = _appConfig.DistanceThreshold,
                    show_total_visitors = _appConfig.ShowTotalVisitors,
                    total_visitors = _appConfig.TotalVisitors,
                    show_past_comments = _appConfig.ShowPastComments,
                    show_all_history = _appConfig.ShowAllHistory,
                }
            });
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "ConfigSyncHandler failed");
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
