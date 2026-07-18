using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Graphics;
using NanoStarControl.Models;
using NanoStarControl.Services;

namespace NanoStarControl.ViewModels;

public partial class RecordDetailViewModel : ObservableObject
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly DatabaseService _databaseService;
    private readonly AppConfig _appConfig;

    [ObservableProperty]
    private RecordDetailDto? _record;

    [ObservableProperty]
    private List<PastRecordDto> _pastRecords = [];

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _hasPastRecords;

    [ObservableProperty]
    private string _requestId = string.Empty;

    public RecordDetailViewModel(IHttpClientFactory httpClientFactory, DatabaseService databaseService, AppConfig appConfig)
    {
        _httpClientFactory = httpClientFactory;
        _databaseService = databaseService;
        _appConfig = appConfig;
    }

    [RelayCommand]
    private async Task LoadAsync(string requestId)
    {
        if (string.IsNullOrEmpty(requestId)) return;
        RequestId = requestId;

        IsLoading = true;
        try
        {
            var localRecord = await _databaseService.GetRecordByRequestIdAsync(requestId);
            if (localRecord == null)
            {
                LogService.Warn($"本地不存在请求 {requestId} 的记录，降级到 HTTP 拉取");
                await LoadFromServerAsync(requestId);
                return;
            }

            Record = MapToRecordDetailDto(localRecord);

            var pastRecords = await _databaseService.GetPastRecordsByFingerprintIndexAsync(
                localRecord.FingerprintIndex, localRecord.RequestId);
            PastRecords = pastRecords.Select(MapToPastRecordDto).ToList();
            HasPastRecords = PastRecords.Count > 0;
        }
        catch (Exception ex)
        {
            LogService.Error(ex, $"加载本地记录失败 {requestId}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadFromServerAsync(string requestId)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("NanoStarServer");
            string url = $"{_appConfig.ServerUrl.TrimEnd('/')}/api/app/history/detail/{requestId}/";

            var response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var detail = JsonSerializer.Deserialize<RecordDetailResponse>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (detail != null)
            {
                Record = detail.Record;
                PastRecords = detail.PastRecords ?? [];
                HasPastRecords = PastRecords.Count > 0;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, $"从服务器加载记录详情失败 {requestId}");
        }
    }

    private static RecordDetailDto MapToRecordDetailDto(VisitorRecord r)
    {
        return new RecordDetailDto
        {
            RequestId = r.RequestId,
            FingerprintIndex = r.FingerprintIndex,
            IpAddress = r.IpAddress,
            Distance = r.Distance,
            Timestamp = r.Timestamp,
            Status = r.Status,
            VisitorAddress = r.VisitorAddress,
            DeviceAddress = r.DeviceAddress,
            VisitorLatitude = r.VisitorLatitude,
            VisitorLongitude = r.VisitorLongitude,
            DeviceLatitude = r.DeviceLatitude,
            DeviceLongitude = r.DeviceLongitude,
            Comments = r.Comments ?? [],
        };
    }

    private static PastRecordDto MapToPastRecordDto(VisitorRecord r)
    {
        return new PastRecordDto
        {
            RequestId = r.RequestId,
            FingerprintIndex = r.FingerprintIndex,
            IpAddress = r.IpAddress,
            Distance = r.Distance,
            Timestamp = r.Timestamp,
            Status = r.Status,
            VisitorAddress = r.VisitorAddress,
            Comments = r.Comments ?? [],
        };
    }
}

// DTO classes for detail response
public class RecordDetailResponse
{
    public RecordDetailDto? Record { get; set; }
    public List<PastRecordDto> PastRecords { get; set; } = [];
}

public class RecordDetailDto
{
    public string RequestId { get; set; } = string.Empty;
    public int FingerprintIndex { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public double Distance { get; set; }
    public long Timestamp { get; set; }
    public string Status { get; set; } = "unknown_error";
    public string VisitorAddress { get; set; } = string.Empty;
    public string DeviceAddress { get; set; } = string.Empty;
    public double? VisitorLatitude { get; set; }
    public double? VisitorLongitude { get; set; }
    public double? DeviceLatitude { get; set; }
    public double? DeviceLongitude { get; set; }
    public List<CommentItem> Comments { get; set; } = [];

    public string TimeString =>
        DateTimeOffset.FromUnixTimeMilliseconds(Timestamp).ToLocalTime().ToString("MM-dd HH:mm:ss");

    private bool IsSuccess => Status == "success";

    public string StatusIcon => IsSuccess ? "✅ 成功" : $"❌ {VisitorRecordStatusExtensions.FromSnakeCase(Status).ToDisplayName()}";

    public string StatusDisplayText => VisitorRecordStatusExtensions.FromSnakeCase(Status).ToDisplayName();

    public Color StatusColor => IsSuccess
        ? Color.FromArgb("#6A8759")
        : Color.FromArgb("#F44336");
}

public class PastRecordDto
{
    public string RequestId { get; set; } = string.Empty;
    public int FingerprintIndex { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public double Distance { get; set; }
    public long Timestamp { get; set; }
    public string Status { get; set; } = "unknown_error";
    public string VisitorAddress { get; set; } = string.Empty;
    public List<CommentItem> Comments { get; set; } = [];

    public string TimeString =>
        DateTimeOffset.FromUnixTimeMilliseconds(Timestamp).ToLocalTime().ToString("MM-dd HH:mm:ss");

    private bool IsSuccess => Status == "success";

    public string StatusIcon => IsSuccess ? "✅" : "❌";
}
