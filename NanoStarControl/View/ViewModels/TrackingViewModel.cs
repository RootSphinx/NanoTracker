using System.Collections.ObjectModel;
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
public partial class TrackingViewModel : ObservableObject, IRecipient<ConnectionStateMessage>
{
    private readonly DatabaseService _databaseService;
    private readonly SignalRService _signalRService;
    private readonly AppConfig _appConfig;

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

    public ObservableCollection<TrackingRecord> RecentSuccessRecords { get; } = new();
    public ObservableCollection<RecordGroup> GroupedRecords { get; } = new();

    public TrackingViewModel(DatabaseService databaseService, SignalRService signalRService, AppConfig appConfig)
    {
        _databaseService = databaseService;
        _signalRService = signalRService;
        _appConfig = appConfig;

        WeakReferenceMessenger.Default.Register(this);
        UpdateStatusText(_signalRService.CurrentState);
    }

    public void Receive(ConnectionStateMessage message)
    {
        UpdateStatusText(message.Value);
    }

    private void UpdateStatusText(HubConnectionState state)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            GuardStatus = state switch
            {
                HubConnectionState.Connected => "已连接到服务器 (在线)",
                HubConnectionState.Reconnecting => "尝试重新连接服务器...",
                HubConnectionState.Disconnected => "与服务器断开 (离线)",
                _ => "未知状态"
            };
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
            }
            else
            {
                CurrentIpAddress = "获取失败";
            }
        }
        catch
        {
            CurrentIpAddress = "网络异常";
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
                _ = ResolveAddressAsync(lastKnown.Latitude, lastKnown.Longitude);
                return;
            }

            // GPS 无信号，用 IP 地理定位兜底
            SetIpFallbackLocation("无信号");
        }
        catch (FeatureNotEnabledException)
        {
            IsGpsEnabled = false;
            GpsStatusText = "已关闭";
            SetIpFallbackLocation("已关闭");
        }
        catch (PermissionException)
        {
            IsGpsEnabled = false;
            GpsStatusText = "无权限";
            SetIpFallbackLocation("无权限");
        }
        catch
        {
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
                MainThread.BeginInvokeOnMainThread(() => CurrentAddress = addr);
            }
        }
        catch
        {
            // 逆地理编码失败不阻塞主流程
        }
    }

    [RelayCommand]
    private async Task LoadRealDataAsync()
    {
        await RefreshDeviceInfoAsync();

        // 从 SQLite 加载访客记录
        try
        {
            var records = await _databaseService.GetAllRecordsDescAsync();
            TotalSuccessCount = records.Count(r => r.IsSuccess);

            var successRecords = records.Where(r => r.IsSuccess).Take(10).ToList();
            RecentSuccessRecords.Clear();
            foreach (var r in successRecords)
            {
                RecentSuccessRecords.Add(new TrackingRecord(
                    r.RequestId,
                    r.IpAddress,
                    r.Distance,
                    DateTimeOffset.FromUnixTimeMilliseconds(r.Timestamp).ToLocalTime().ToString("MM-dd HH:mm:ss"),
                    r.IsSuccess));
            }

            // 按日期分组
            var grouped = records
                .GroupBy(r => DateTimeOffset.FromUnixTimeMilliseconds(r.Timestamp).ToLocalTime().ToString("yyyy-MM-dd"))
                .Select(g => new RecordGroup(g.Key, g.Select(r => new TrackingRecord(
                    r.RequestId,
                    r.IpAddress,
                    r.Distance,
                    DateTimeOffset.FromUnixTimeMilliseconds(r.Timestamp).ToLocalTime().ToString("HH:mm:ss"),
                    r.IsSuccess)).ToList()))
                .ToList();

            GroupedRecords.Clear();
            foreach (var group in grouped)
            {
                GroupedRecords.Add(group);
            }
        }
        catch { }
    }
}
