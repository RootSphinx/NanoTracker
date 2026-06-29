using System.Text.Json;
using NanoStarControl.Interfaces;
using NanoStarControl.Services;

namespace NanoStarControl.Modules;

// 处理服务器下发的 PULL_DATA 指令
// 当 FCM Payload 超过 2KB 时，服务器不下发完整数据，改为下发此指令
// 客户端收到后主动发起 HTTP GET 拉取大体积历史数据
public class PullDataHandler : IActionHandler
{
    private readonly DataSyncService _dataSyncService;

    public PullDataHandler(DataSyncService dataSyncService)
    {
        _dataSyncService = dataSyncService;
    }

    public string ActionName => "PULL_DATA";

    public async Task<object?> ExecuteAsync(string requestId, JsonElement requestData)
    {
        try
        {
            string module = "tracking";
            if (requestData.TryGetProperty("module", out var moduleElement))
                module = moduleElement.GetString() ?? "tracking";

            int synced = await _dataSyncService.SyncHistoricalDataAsync(module);

            return new
            {
                action = "PULL_DATA_ACK",
                request_id = requestId,
                status = synced >= 0 ? "completed" : "failed",
                synced_count = Math.Max(0, synced),
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "PullDataHandler failed");
            return new
            {
                action = "PULL_DATA_ACK",
                request_id = requestId,
                status = "error",
                error = ex.Message,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }
    }
}