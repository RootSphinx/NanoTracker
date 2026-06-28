using System.Diagnostics;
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

    // 返回值：>0 同步成功条数，0 无新数据，-1 同步失败
    public async Task<int> SyncHistoricalDataAsync(string module)
    {
        try
        {
            long lastSync = await _databaseService.GetLastRecordTimestampAsync();

            var client = _httpClientFactory.CreateClient("NanoStarServer");
            string url = $"{_appConfig.ServerUrl.TrimEnd('/')}/api/app/history" +
                         $"?module={module}&last_sync={lastSync}";

            Debug.WriteLine($"[DataSyncService] Fetching: {url}");

            var response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var records = JsonSerializer.Deserialize<List<VisitorRecord>>(json, JsonOptions);

            if (records == null || records.Count == 0)
                return 0;

            int count = await _databaseService.InsertRecordsBulkAsync(records);

            // 广播完成消息，供 ViewModel 刷新 UI
            WeakReferenceMessenger.Default.Send(new DataSyncedMessage(count));

            Debug.WriteLine($"[DataSyncService] Synced {count} records (received {records.Count} from server)");
            return count;
        }
        catch (HttpRequestException ex)
        {
            Debug.WriteLine($"[DataSyncService] HTTP error: {ex.Message}");
            return -1;
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"[DataSyncService] JSON parse error: {ex.Message}");
            return -1;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[DataSyncService] Unexpected error: {ex.Message}");
            return -1;
        }
    }
}
