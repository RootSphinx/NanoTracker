using System.Net.Http.Json;
using System.Text.Json;
using CommunityToolkit.Mvvm.Messaging;
using NanoStarControl.Messages;
using NanoStarControl.Models;

namespace NanoStarControl.Services;

// HTTP 历史数据拉取服务：大体积数据走 HTTP 而非 SignalR，避免阻塞心跳
public class DataSyncService
{
    private readonly AppConfig _appConfig;
    private readonly DatabaseService _databaseService;
    private readonly IHttpClientFactory _httpClientFactory;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public DataSyncService(
        AppConfig appConfig,
        DatabaseService databaseService,
        IHttpClientFactory httpClientFactory)
    {
        _appConfig = appConfig;
        _databaseService = databaseService;
        _httpClientFactory = httpClientFactory;
    }

    // 响应 DTO
    private class HistoryResponse
    {
        public List<VisitorRecord> Records { get; set; } = [];
        public bool HasMore { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("max_updated_at")]
        public long MaxUpdatedAt { get; set; }
    }

    // 返回值：>0 同步成功条数，0 无新数据，-1 同步失败
    public async Task<int> SyncHistoricalDataAsync(string module, bool forceSync = false)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("NanoStarServer");
            int totalSynced = 0;
            long cursor = forceSync?0: _appConfig.LastSyncUpdatedAt;
            int pageSize = _appConfig.HistoryPageSize;

            while (true)
            {
                string url = $"{_appConfig.ServerUrl.TrimEnd('/')}/api/app/history" +
                             $"?module={module}&last_updated_at={cursor}&limit={pageSize}";

                LogService.Info($"Fetching history: {url}");

                var response = await client.GetAsync(url);
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync();
                var history = JsonSerializer.Deserialize<HistoryResponse>(json, JsonOptions);

                if (history?.Records == null || history.Records.Count == 0)
                    break;

                int count = await _databaseService.InsertRecordsBulkAsync(history.Records);
                totalSynced += count;

                if (!history.HasMore)
                {
                    cursor = history.MaxUpdatedAt;
                    break;
                }

                cursor = history.MaxUpdatedAt;
                LogService.Info($"Synced {count} records (page), cursor={cursor}, has_more=true");
            }

            // 全部成功后更新游标
            /*if (totalSynced > 0 && cursor > _appConfig.LastSyncUpdatedAt)
            {
                _appConfig.LastSyncUpdatedAt = cursor;
            }*/

            _appConfig.LastSyncUpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            
            // 广播完成消息，供 ViewModel 刷新 UI
            WeakReferenceMessenger.Default.Send(new DataSyncedMessage(totalSynced));

            LogService.Info($"Synced {totalSynced} records total");
            return totalSynced;
        }
        catch (HttpRequestException ex)
        {
            LogService.Warn($"History sync HTTP error: {ex.Message}");
            return -1;
        }
        catch (JsonException ex)
        {
            LogService.Error($"History sync JSON parse error: {ex.Message}");
            return -1;
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "History sync unexpected error");
            return -1;
        }
    }
}
