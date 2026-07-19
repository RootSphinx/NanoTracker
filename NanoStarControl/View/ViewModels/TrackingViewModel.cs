using System.Diagnostics;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Maui.Devices.Sensors;
using NanoStarControl.Messages;
using NanoStarControl.Models;
using NanoStarControl.Services;

namespace NanoStarControl.ViewModels;

// 实现 IRecipient 接口以接收广播
public partial class TrackingViewModel : ObservableObject,
    IRecipient<ConnectionStateMessage>,
    IRecipient<ConfigUpdatedMessage>,
    IRecipient<DeviceLocationUpdatedMessage>,
    IRecipient<NewVisitorArrivedMessage>,
    IRecipient<DataSyncedMessage>
{
    private readonly DatabaseService _databaseService;
    private readonly SignalRService _signalRService;
    private readonly AppConfig _appConfig;
    private readonly DataSyncService _dataSyncService;

    [ObservableProperty]
    private int totalSuccessCount;

    [ObservableProperty]
    private string guardStatus = "获取状态中...";

    [ObservableProperty]
    private string currentIpAddress = "检测中...";

    [ObservableProperty]
    private bool isGpsEnabled;

    [ObservableProperty]
    private string gpsStatusText = "检测中...";

    [ObservableProperty]
    private string currentLocation = "获取中...";

    [ObservableProperty]
    private string currentAddress = "";

    [ObservableProperty]
    private bool isTrackingEnabled;

    [ObservableProperty]
    private double distanceThreshold;

    [ObservableProperty]
    private int totalVisitors;

    [ObservableProperty]
    private bool showTotalVisitors;

    public string TrackingStatusText => DistanceThreshold == -1 ? "未连接" :
                                         IsTrackingEnabled ? "已启用" : "已停用";
    public Color TrackingStatusColor => DistanceThreshold == -1 ? Color.FromArgb("#E53935") :
                                          IsTrackingEnabled ? Color.FromArgb("#6A8759") : Color.FromArgb("#E53935");

    public string LastSyncTimeText => FormatRelativeTime(_appConfig.LastSyncUpdatedAt);

    // 弃用 ObservableCollection：每 Add 一次触发一次 CollectionView Layout。
    // 改用 List + SetProperty 整体替换 —— N 条数据只触发布局 1 次
    private List<TrackingRecord> _recentSuccessRecords = [];
    public List<TrackingRecord> RecentSuccessRecords
    {
        get => _recentSuccessRecords;
        set => SetProperty(ref _recentSuccessRecords, value);
    }

    private List<VisitorRecord> _allRecords = [];
    private List<RecordGroup> _groupedRecords = [];
    public List<RecordGroup> GroupedRecords
    {
        get => _groupedRecords;
        set => SetProperty(ref _groupedRecords, value);
    }

    public enum RecordFilter { All, Success, Fail }

    [ObservableProperty]
    private RecordFilter _filterMode = RecordFilter.All;

    // 失败子类型筛选：null 表示不筛选（显示全部失败类型）
    [ObservableProperty]
    private string? _failSubFilter;

    // 是否展开失败子类型筛选按钮
    [ObservableProperty]
    private bool _isFailSubFilterExpanded;

    // ===================== 按钮颜色绑定 =====================

    public string FailButtonText => IsFailSubFilterExpanded ? "✗ 失败 ▲" : "✗ 失败 ▼";

    // 主筛选按钮颜色
    public Color AllButtonBgColor => FilterMode == RecordFilter.All
        ? Color.FromArgb("#4E5254") : Color.FromArgb("#3C3F41");
    public Color AllButtonTextColor => FilterMode == RecordFilter.All
        ? Color.FromArgb("#FFFFFF") : Color.FromArgb("#A9B7C6");

    public Color SuccessButtonBgColor => FilterMode == RecordFilter.Success
        ? Color.FromArgb("#1B4A1B") : Color.FromArgb("#3C3F41");
    public Color SuccessButtonTextColor => FilterMode == RecordFilter.Success
        ? Color.FromArgb("#4CAF50") : Color.FromArgb("#6A8759");

    public Color FailButtonBgColor => FilterMode == RecordFilter.Fail
        ? Color.FromArgb("#7A2B2B") : Color.FromArgb("#3C3F41");
    public Color FailButtonTextColor => FilterMode == RecordFilter.Fail
        ? Color.FromArgb("#FF6B6B") : Color.FromArgb("#E53935");

    // 子筛选按钮颜色 — "全部失败"
    public Color FailAllButtonBgColor => FilterMode == RecordFilter.Fail && FailSubFilter is null
        ? Color.FromArgb("#7A2B2B") : Color.FromArgb("#4A2B2B");
    public Color FailAllButtonTextColor => FilterMode == RecordFilter.Fail && FailSubFilter is null
        ? Color.FromArgb("#FF6B6B") : Color.FromArgb("#CC6666");

    // 子筛选按钮颜色 — 各失败类型
    public Color DeviceOfflineButtonBgColor => FailSubFilter == "device_offline"
        ? Color.FromArgb("#7A2B2B") : Color.FromArgb("#4A2B2B");
    public Color DeviceOfflineButtonTextColor => FailSubFilter == "device_offline"
        ? Color.FromArgb("#FF6B6B") : Color.FromArgb("#CC6666");

    public Color VisitorLocationMissingButtonBgColor => FailSubFilter == "visitor_location_missing"
        ? Color.FromArgb("#7A2B2B") : Color.FromArgb("#4A2B2B");
    public Color VisitorLocationMissingButtonTextColor => FailSubFilter == "visitor_location_missing"
        ? Color.FromArgb("#FF6B6B") : Color.FromArgb("#CC6666");

    public Color HostLocationMissingButtonBgColor => FailSubFilter == "host_location_missing"
        ? Color.FromArgb("#7A2B2B") : Color.FromArgb("#4A2B2B");
    public Color HostLocationMissingButtonTextColor => FailSubFilter == "host_location_missing"
        ? Color.FromArgb("#FF6B6B") : Color.FromArgb("#CC6666");

    public Color DeviceTooFarButtonBgColor => FailSubFilter == "device_too_far"
        ? Color.FromArgb("#7A2B2B") : Color.FromArgb("#4A2B2B");
    public Color DeviceTooFarButtonTextColor => FailSubFilter == "device_too_far"
        ? Color.FromArgb("#FF6B6B") : Color.FromArgb("#CC6666");

    public Color UnknownErrorButtonBgColor => FailSubFilter == "unknown_error"
        ? Color.FromArgb("#7A2B2B") : Color.FromArgb("#4A2B2B");
    public Color UnknownErrorButtonTextColor => FailSubFilter == "unknown_error"
        ? Color.FromArgb("#FF6B6B") : Color.FromArgb("#CC6666");

    // ===================== FilterMode / FailSubFilter 变更通知 =====================

    partial void OnFilterModeChanged(RecordFilter value)
    {
        // Auto-close sub-filter when switching away from Fail mode
        if (value != RecordFilter.Fail)
            IsFailSubFilterExpanded = false;

        OnPropertyChanged(nameof(AllButtonBgColor));
        OnPropertyChanged(nameof(AllButtonTextColor));
        OnPropertyChanged(nameof(SuccessButtonBgColor));
        OnPropertyChanged(nameof(SuccessButtonTextColor));
        OnPropertyChanged(nameof(FailButtonBgColor));
        OnPropertyChanged(nameof(FailButtonTextColor));
        OnPropertyChanged(nameof(FailButtonText));
        OnPropertyChanged(nameof(FailAllButtonBgColor));
        OnPropertyChanged(nameof(FailAllButtonTextColor));
    }

    partial void OnFailSubFilterChanged(string? value)
    {
        OnPropertyChanged(nameof(FilterLabel));
        OnPropertyChanged(nameof(FailAllButtonBgColor));
        OnPropertyChanged(nameof(FailAllButtonTextColor));
        OnPropertyChanged(nameof(DeviceOfflineButtonBgColor));
        OnPropertyChanged(nameof(DeviceOfflineButtonTextColor));
        OnPropertyChanged(nameof(VisitorLocationMissingButtonBgColor));
        OnPropertyChanged(nameof(VisitorLocationMissingButtonTextColor));
        OnPropertyChanged(nameof(HostLocationMissingButtonBgColor));
        OnPropertyChanged(nameof(HostLocationMissingButtonTextColor));
        OnPropertyChanged(nameof(DeviceTooFarButtonBgColor));
        OnPropertyChanged(nameof(DeviceTooFarButtonTextColor));
        OnPropertyChanged(nameof(UnknownErrorButtonBgColor));
        OnPropertyChanged(nameof(UnknownErrorButtonTextColor));
    }

    partial void OnIsFailSubFilterExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(FailButtonText));
    }

    public string FilterLabel => FilterMode switch
    {
        RecordFilter.Success => "仅成功",
        RecordFilter.Fail => FailSubFilter is not null
            ? $"失败 - {VisitorRecordStatusExtensions.FromSnakeCase(FailSubFilter).ToDisplayName()}"
            : "仅失败",
        _ => "全部"
    };

    public TrackingViewModel(DatabaseService databaseService, SignalRService signalRService, AppConfig appConfig, DataSyncService dataSyncService)
    {
        _databaseService = databaseService;
        _signalRService = signalRService;
        _appConfig = appConfig;
        _dataSyncService = dataSyncService;

        WeakReferenceMessenger.Default.Register<ConnectionStateMessage>(this);
        WeakReferenceMessenger.Default.Register<ConfigUpdatedMessage>(this);
        WeakReferenceMessenger.Default.Register<DeviceLocationUpdatedMessage>(this);
        WeakReferenceMessenger.Default.Register<NewVisitorArrivedMessage>(this);
        WeakReferenceMessenger.Default.Register<DataSyncedMessage>(this);

        // 初始状态
        GuardStatus = _signalRService.CurrentState switch
        {
            HubConnectionState.Connected => "已连接到服务器 (在线)",
            HubConnectionState.Reconnecting => "尝试重新连接服务器...",
            _ => "与服务器断开 (离线)"
        };
        if (_signalRService.CurrentState == HubConnectionState.Disconnected)
        {
            IsTrackingEnabled = false;
            DistanceThreshold = -1;
        }

        // 初始加载新配置
        ShowTotalVisitors = _appConfig.ShowTotalVisitors;
        TotalVisitors = _appConfig.TotalVisitors;
    }

    private CancellationTokenSource? _timerCts;

    public void StartLastSyncTimer()
    {
        StopLastSyncTimer();
        _timerCts = new CancellationTokenSource();
        var token = _timerCts.Token;
        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(1000, token);
                    MainThread.BeginInvokeOnMainThread(() => OnPropertyChanged(nameof(LastSyncTimeText)));
                }
                catch (TaskCanceledException) { break; }
            }
        }, token);
    }

    public void StopLastSyncTimer()
    {
        _timerCts?.Cancel();
        _timerCts = null;
    }

    public void Receive(ConnectionStateMessage message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            GuardStatus = message.Value switch
            {
                HubConnectionState.Connected => "已连接到服务器 (在线)",
                HubConnectionState.Reconnecting => "尝试重新连接服务器...",
                HubConnectionState.Disconnected => "与服务器断开 (离线)",
                _ => "未知状态"
            };

            // 断连时重置追踪开关和阈值，直到下次 UPDATE_CONFIG 下发恢复
            if (message.Value == HubConnectionState.Disconnected)
            {
                IsTrackingEnabled = false;
                DistanceThreshold = -1;
            }
        });
    }

    public void Receive(ConfigUpdatedMessage message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            IsTrackingEnabled = _appConfig.IsTrackingEnabled;
            DistanceThreshold = _appConfig.DistanceThreshold;
            ShowTotalVisitors = _appConfig.ShowTotalVisitors;
            TotalVisitors = _appConfig.TotalVisitors;
        });
    }

    // uapis.cn 返回结构
    private record IpGeoResponse(string ip, string region, string isp, double latitude, double longitude);

    // 腾讯地图逆地理编码返回结构（仅取必要字段）
    private record GeocoderResult(string address, GeocoderFormattedAddresses formatted_addresses);
    private record GeocoderFormattedAddresses(string recommend);
    private record GeocoderResponse(int status, string message, GeocoderResult result);

    private static readonly HttpClient IpApiClient = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static readonly HttpClient GeocoderClient = new() { Timeout = TimeSpan.FromSeconds(5) };
    private IpGeoResponse? _lastGeoResponse;

    // 刷新设备实时信息：公网 IP → GPS 定位（失败则用 IP 地理定位兜底）
    public async Task RefreshDeviceInfoAsync()
    {
        // 第 1 步：通过 uapis.cn 获取公网 IP 与粗略地理位置
        try
        {
            var url = $"{_appConfig.IpApiEndpoint}?source=commercial&key={_appConfig.IpApiKey}";
            var json = await IpApiClient.GetStringAsync(url);
            _lastGeoResponse = JsonSerializer.Deserialize<IpGeoResponse>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (_lastGeoResponse != null)
            {
                CurrentIpAddress = _lastGeoResponse.ip;
                LogService.Info($"公网IP获取成功: {_lastGeoResponse.ip}, 归属: {_lastGeoResponse.region}, ISP: {_lastGeoResponse.isp}");
            }
            else
            {
                CurrentIpAddress = "获取失败";
                LogService.Warn("IP API 返回空数据");
            }
        }
        catch (Exception ex)
        {
            CurrentIpAddress = "网络异常";
            LogService.Warn($"IP API lookup failed: {ex.Message}");
        }

        // 第 2 步：检测 GPS 并获取高精度位置；失败则用 IP 定位兜底
        try
        {
            var request = new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(5));
            var location = await Geolocation.Default.GetLocationAsync(request);

            if (location != null)
            {
                IsGpsEnabled = true;
                GpsStatusText = "已开启";
                CurrentLocation = $"{location.Latitude:F6}, {location.Longitude:F6} (±{location.Accuracy:F1}m)";
                LogService.Info($"GPS定位成功: {location.Latitude:F6},{location.Longitude:F6} 精度{location.Accuracy:F1}m");
                _ = ResolveAddressAsync(location.Latitude, location.Longitude);
                return;
            }

            // GPS 可用但当前无信号，降级取系统缓存
            var lastKnown = await Geolocation.Default.GetLastKnownLocationAsync();
            if (lastKnown != null)
            {
                IsGpsEnabled = true;
                GpsStatusText = "已开启 (缓存)";
                CurrentLocation = $"{lastKnown.Latitude:F6}, {lastKnown.Longitude:F6}";
                LogService.Info($"GPS无信号，使用缓存位置: {lastKnown.Latitude:F6},{lastKnown.Longitude:F6}");
                _ = ResolveAddressAsync(lastKnown.Latitude, lastKnown.Longitude);
                return;
            }

            // GPS 无信号，用 IP 地理定位兜底
            LogService.Warn("GPS无信号且无缓存，降级为IP定位");
            SetIpFallbackLocation("无信号");
        }
        catch (FeatureNotEnabledException)
        {
            LogService.Warn("GPS feature not enabled");
            IsGpsEnabled = false;
            GpsStatusText = "已关闭";
            SetIpFallbackLocation("已关闭");
        }
        catch (PermissionException)
        {
            LogService.Warn("GPS permission denied");
            IsGpsEnabled = false;
            GpsStatusText = "无权限";
            SetIpFallbackLocation("无权限");
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "GPS location error");
            IsGpsEnabled = false;
            GpsStatusText = "未知";
            SetIpFallbackLocation("未知");
        }
    }

    private void SetIpFallbackLocation(string gpsState)
    {
        if (_lastGeoResponse != null)
        {
            CurrentLocation = $"{_lastGeoResponse.latitude:F6}, {_lastGeoResponse.longitude:F6} (IP定位)";
            CurrentAddress = _lastGeoResponse.region;
            _ = ResolveAddressAsync(_lastGeoResponse.latitude, _lastGeoResponse.longitude);
        }
        else
        {
            CurrentLocation = $"GPS {gpsState}，IP 定位不可用";
            CurrentAddress = "";
        }
    }

    // 调用腾讯地图逆地理编码 API 将经纬度转为人类可读地址
    private async Task ResolveAddressAsync(double lat, double lng)
    {
        try
        {
            var url = $"{_appConfig.GeocoderApiEndpoint}?key={_appConfig.GeocoderApiKey}&location={lat},{lng}&get_poi=1";
            var json = await GeocoderClient.GetStringAsync(url);
            var geo = JsonSerializer.Deserialize<GeocoderResponse>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (geo is { status: 0, result: not null })
            {
                var addr = geo.result.formatted_addresses?.recommend ?? geo.result.address;
                LogService.Info($"逆地理编码成功: ({lat:F6},{lng:F6}) → {addr}");
                MainThread.BeginInvokeOnMainThread(() => CurrentAddress = addr);
            }
            else
            {
                LogService.Warn($"逆地理编码返回异常 status={geo?.status}: {geo?.message}");
            }
        }
        catch (Exception ex)
        {
            LogService.Warn($"Reverse geocoding failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task LoadRealDataAsync()
    {
        // 仅在已连接状态下同步服务器配置；断连时保持 DistanceThreshold=-1 的"未连接"状态
        if (_signalRService.CurrentState == HubConnectionState.Connected)
        {
            IsTrackingEnabled = _appConfig.IsTrackingEnabled;
            DistanceThreshold = _appConfig.DistanceThreshold;
            ShowTotalVisitors = _appConfig.ShowTotalVisitors;
            TotalVisitors = _appConfig.TotalVisitors;
        }

        // 从 SQLite 加载访客记录（后台线程处理，避免 UI 卡顿）
        try
        {
            var records = await _databaseService.GetAllRecordsDescAsync().ConfigureAwait(false);
            _allRecords = records;

            var totalSuccess = records.Count(r => r.Status == "success");

            var successRecords = records.Where(r => r.Status == "success").Take(10).Select(ToTrackingRecord).ToList();

            var grouped = BuildGroupedRecords(records);

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                TotalSuccessCount = totalSuccess;
                RecentSuccessRecords = successRecords;
                GroupedRecords = grouped;
            });
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "LoadRealData failed");
        }
    }

    private static TrackingRecord ToTrackingRecord(VisitorRecord r)
    {
        var comments = string.IsNullOrEmpty(r.CommentsJson) ? [] : r.Comments;
        return new TrackingRecord(
            r.RequestId, r.IpAddress, r.Distance,
            DateTimeOffset.FromUnixTimeMilliseconds(r.Timestamp).ToLocalTime().ToString("MM-dd HH:mm:ss"),
            r.Status, r.Comment,
            r.VisitorLatitude, r.VisitorLongitude, r.VisitorAddress,
            r.DeviceLatitude, r.DeviceLongitude,
            r.DeviceAddress,
            r.FingerprintIndex,
            comments);
    }

    private static List<RecordGroup> BuildGroupedRecords(List<VisitorRecord> records)
    {
        return records
            .GroupBy(r => DateTimeOffset.FromUnixTimeMilliseconds(r.Timestamp).ToLocalTime().ToString("yyyy-MM-dd"))
            .Select(g => new RecordGroup(g.Key, g.Select(ToTrackingRecord).ToList()))
            .ToList();
    }

    private void ApplyFilter()
    {
        var filtered = FilterMode switch
        {
            RecordFilter.Success => _allRecords.Where(r => r.Status == "success").ToList(),
            RecordFilter.Fail => FailSubFilter is not null
                ? _allRecords.Where(r => r.Status == FailSubFilter).ToList()
                : _allRecords.Where(r => r.Status != "success").ToList(),
            _ => _allRecords
        };
        GroupedRecords = BuildGroupedRecords(filtered);
    }

    // 失败子类型列表（供 UI 绑定）
    public static List<VisitorRecordStatus> FailSubTypes => new()
    {
        VisitorRecordStatus.DeviceOffline,
        VisitorRecordStatus.VisitorLocationMissing,
        VisitorRecordStatus.HostLocationMissing,
        VisitorRecordStatus.DeviceTooFar,
        VisitorRecordStatus.UnknownError,
    };

    [RelayCommand]
    private void ShowAllRecords() { FilterMode = RecordFilter.All; FailSubFilter = null; IsFailSubFilterExpanded = false; ApplyFilter(); }

    [RelayCommand]
    private void ShowSuccessOnly() { FilterMode = RecordFilter.Success; FailSubFilter = null; IsFailSubFilterExpanded = false; ApplyFilter(); }

    [RelayCommand]
    private void ToggleFailMode()
    {
        if (FilterMode == RecordFilter.Fail)
        {
            // Already in fail mode — toggle sub-filter expansion
            IsFailSubFilterExpanded = !IsFailSubFilterExpanded;
        }
        else
        {
            // Enter fail mode, show all failures, and expand sub-filter
            FilterMode = RecordFilter.Fail;
            FailSubFilter = null;
            IsFailSubFilterExpanded = true;
            ApplyFilter();
        }
    }

    [RelayCommand]
    private void ShowFailOnly() { FilterMode = RecordFilter.Fail; FailSubFilter = null; ApplyFilter(); }

    [RelayCommand]
    private void FilterFailSubType(string statusSnakeCase)
    {
        FilterMode = RecordFilter.Fail;
        FailSubFilter = statusSnakeCase;
        ApplyFilter();
    }

    [RelayCommand]
    private async Task RefreshLocationAsync()
    {
        CurrentLocation = "获取中...";
        CurrentAddress = "";
        await RefreshDeviceInfoAsync();
    }

    /// <summary>长按已触发时跳过下一次短按，防止手势冲突</summary>
    private bool _skipNextTap;

    [RelayCommand]
    private async Task SyncHistoryCompleteAsync()
    {
        _skipNextTap = true;
        //CurrentLocation= "SyncHistoryCompleteAsync";
        var result = await Shell.Current.DisplayAlertAsync("完全同步", "是否要进行完全同步,此操作会清空本地数据,并重新同步所有历史记录。可能会消耗一些流量与时间,请确认是否继续。", 
            "确定", "取消");
        if (result)
        {
            try
            {
                LogService.Info("Tracking: 完全同步历史记录...");
                var count = await _dataSyncService.SyncHistoricalDataAsync("tracking",true);
                if (count > 0)
                    LogService.Info($"Tracking: 同步了 {count} 条新记录");
                else if (count == 0)
                    LogService.Info("Tracking: 无新记录");
            }
            catch (Exception ex)
            {
                LogService.Error(ex, "SyncHistory failed");
            }
            // 无论有无新数据，刷新本地列表
            if (LoadRealDataCommand.CanExecute(null))
                await LoadRealDataCommand.ExecuteAsync(null);
        }
        else
        {
            LogService.Info("Tracking: 取消完全同步历史记录");
        }
    }
    
    [RelayCommand]
    private async Task SyncHistoryAsync()
    {
        if (_skipNextTap)
        {
            _skipNextTap = false;
            return;
        }
        //CurrentLocation= "SyncHistoryAsync";
        try
        {
            LogService.Info("Tracking: 手动同步历史记录...");
            var count = await _dataSyncService.SyncHistoricalDataAsync("tracking");
            if (count > 0)
                LogService.Info($"Tracking: 同步了 {count} 条新记录");
            else if (count == 0)
                LogService.Info("Tracking: 无新记录");
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "SyncHistory failed");
        }
        // 无论有无新数据，刷新本地列表
        if (LoadRealDataCommand.CanExecute(null))
            await LoadRealDataCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task CardTapped(TrackingRecord record)
    {
        if (string.IsNullOrEmpty(record.RequestId)) return;
        await Shell.Current.GoToAsync($"recordDetail?requestId={record.RequestId}");
    }

    partial void OnIsTrackingEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(TrackingStatusText));
        OnPropertyChanged(nameof(TrackingStatusColor));
    }

    partial void OnDistanceThresholdChanged(double value)
    {
        OnPropertyChanged(nameof(TrackingStatusText));
        OnPropertyChanged(nameof(TrackingStatusColor));
    }

    public void Receive(DeviceLocationUpdatedMessage message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            var sourceLabel = message.Value switch
            {
                "gps" => "GPS",
                "cached" => "GPS(缓存)",
                "ip_fallback" => "IP定位",
                _ => message.Value
            };
            CurrentLocation = $"{message.Latitude:F6}, {message.Longitude:F6} "
                            + $"(±{message.Accuracy:F0}m, {sourceLabel})";
        });
    }

    public void Receive(DataSyncedMessage message)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            OnPropertyChanged(nameof(LastSyncTimeText));
            if (LoadRealDataCommand.CanExecute(null))
                await LoadRealDataCommand.ExecuteAsync(null);
        });
    }

    public void Receive(NewVisitorArrivedMessage message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            var vr = message.Value;

            // 评论通知（无坐标、距离为0）→ 仅更新已有记录的评论字段
            bool isCommentOnly = !string.IsNullOrEmpty(vr.Comment)
                && vr.Distance == 0
                && vr.VisitorLatitude == null
                && vr.DeviceLatitude == null;

            if (isCommentOnly)
            {
                var existing = _allRecords.FirstOrDefault(r => r.RequestId == vr.RequestId);
                if (existing != null)
                {
                    existing.Comment = vr.Comment;
                    if (!string.IsNullOrEmpty(vr.CommentsJson))
                        existing.CommentsJson = vr.CommentsJson;
                    ApplyFilter();
                }
            }
            else
            {
                _allRecords.Insert(0, vr);
                ApplyFilter();
                if (vr.Status == "success")
                {
                    TotalSuccessCount++;
                    RecentSuccessRecords = _allRecords
                        .Where(r => r.Status == "success").Take(10)
                        .Select(ToTrackingRecord).ToList();
                }
            }
        });
    }

    private static string FormatRelativeTime(long timestampMs)
    {
        if (timestampMs <= 0)
            return "尚未同步";

        var now = DateTimeOffset.UtcNow;
        var time = DateTimeOffset.FromUnixTimeMilliseconds(timestampMs);
        var diff = now - time;

        if (diff.TotalSeconds < 15)
            return "刚刚";
        if (diff.TotalSeconds < 60)
            return $"{diff.Seconds}秒前";

        if (diff.TotalMinutes < 60)
        {
            int minutes = (int)diff.TotalMinutes;
            int seconds = diff.Seconds;
            return seconds > 0 ? $"{minutes}分{seconds}秒前" : $"{minutes}分钟前";
        }

        if (diff.TotalHours < 24)
        {
            int hours = (int)diff.TotalHours;
            int minutes = diff.Minutes;
            return minutes > 0 ? $"{hours}小时{minutes}分前" : $"{hours}小时前";
        }

        if (diff.TotalDays < 7)
        {
            int days = (int)diff.TotalDays;
            return days == 1 ? "昨天" : $"{days}天前";
        }

        return time.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    }
}
