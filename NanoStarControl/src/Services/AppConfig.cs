using Microsoft.Maui.Storage;
using NanoStarControl.Core;

namespace NanoStarControl.Services;

public class AppConfig
{
    // ... 你的常量定义保持不变 ...
    private const string KeyServerUrl = "server_url";
    private const string KeyToken = "auth_token";
    private const string KeyReportLocationEndpoint = "report_location_endpoint";
    private const string KeyFcmTokenUpdateEndpoint = "fcm_token_update_endpoint";
    private const string KeyDeviceId = "device_id";
    private const string KeyIsTrackingEnabled = "is_tracking_enabled";
    private const string KeyDistanceThreshold = "distance_threshold";
    private const string KeyActionCallbackEndpoint = "action_callback_endpoint";
    private const string KeyConfigLastModified = "config_last_modified";
    private const string KeyFcmToken = "fcm_token";
    private const string KeyIpApiEndpoint = "ip_api_endpoint";
    private const string KeyIpApiKey = "ip_api_key";
    private const string KeyGeocoderApiEndpoint = "geocoder_api_endpoint";
    private const string KeyGeocoderApiKey = "geocoder_api_key";

    private const string DefaultServerUrl = "https://your-django-server.com";
    private const string DefaultReportEndpoint = "/api/app/report-location";
    private const string DefaultFcmEndpoint = "/api/fcm/register-token";
    private const string DefaultActionCallbackEndpoint = "/api/app/action-callback";
    private const string DefaultIpApiEndpoint = "https://uapis.cn/api/v1/network/myip";
    private const string DefaultIpApiKey = "uapi-toxkaqcsejTkBG1XN1INY18GGQ5eiSsOWYiI9pAE";
    private const string DefaultGeocoderApiEndpoint = "https://apis.map.qq.com/ws/geocoder/v1";
    private const string DefaultGeocoderApiKey = "QHABZ-H64CB-HQXUG-NVQJ5-PWYWO-FGBSG";
    private const bool DefaultIsTrackingEnabled = false;
    private const double DefaultDistanceThreshold = -1;

    private string? _deviceId;

    [ConfigItem("服务器地址", "Django后端的完整域名或IP (含 http/https)")]
    public string ServerUrl
    {
        get => Preferences.Default.Get(KeyServerUrl, DefaultServerUrl);
        set => Preferences.Default.Set(KeyServerUrl, value);
    }

    [ConfigItem("认证密钥 (Token)", "用于与服务器通信的全局身份验证凭证", isSecret: true)]
    public string Token
    {
        get => Preferences.Default.Get(KeyToken, "nanostar2026");
        set => Preferences.Default.Set(KeyToken, value);
    }

    [ConfigItem("位置上报 API", "静默唤醒时使用的 HTTP 上报接口路由")]
    public string ReportLocationEndpoint
    {
        get => Preferences.Default.Get(KeyReportLocationEndpoint, DefaultReportEndpoint);
        set => Preferences.Default.Set(KeyReportLocationEndpoint, value);
    }

    [ConfigItem("FCM Token 更新 API", "设备推送 Token 变化时的同步接口")]
    public string FcmTokenUpdateEndpoint
    {
        get => Preferences.Default.Get(KeyFcmTokenUpdateEndpoint, DefaultFcmEndpoint);
        set => Preferences.Default.Set(KeyFcmTokenUpdateEndpoint, value);
    }

    [ConfigItem("离线回调 API", "长连接断开时异步回传结果的泛型接口")]
    public string ActionCallbackEndpoint
    {
        get => Preferences.Default.Get(KeyActionCallbackEndpoint, DefaultActionCallbackEndpoint);
        set => Preferences.Default.Set(KeyActionCallbackEndpoint, value);
    }

    [ConfigItem("IP 定位 API", "公网 IP 与地理定位查询接口地址")]
    public string IpApiEndpoint
    {
        get => Preferences.Default.Get(KeyIpApiEndpoint, DefaultIpApiEndpoint);
        set => Preferences.Default.Set(KeyIpApiEndpoint, value);
    }

    [ConfigItem("IP 定位 API 密钥", "uapis.cn 的 API 访问密钥", isSecret: true)]
    public string IpApiKey
    {
        get => Preferences.Default.Get(KeyIpApiKey, DefaultIpApiKey);
        set => Preferences.Default.Set(KeyIpApiKey, value);
    }

    [ConfigItem("逆地理编码 API", "腾讯地图逆地理编码接口地址")]
    public string GeocoderApiEndpoint
    {
        get => Preferences.Default.Get(KeyGeocoderApiEndpoint, DefaultGeocoderApiEndpoint);
        set => Preferences.Default.Set(KeyGeocoderApiEndpoint, value);
    }

    [ConfigItem("逆地理编码 API 密钥", "腾讯地图 API 访问密钥", isSecret: true)]
    public string GeocoderApiKey
    {
        get => Preferences.Default.Get(KeyGeocoderApiKey, DefaultGeocoderApiKey);
        set => Preferences.Default.Set(KeyGeocoderApiKey, value);
    }

    // 组合属性不加标签，它们不会出现在 UI 设置列表中
    public string FullReportLocationUrl => $"{ServerUrl.TrimEnd('/')}/{ReportLocationEndpoint.TrimStart('/')}";
    public string FullFcmTokenUpdateUrl => $"{ServerUrl.TrimEnd('/')}/{FcmTokenUpdateEndpoint.TrimStart('/')}";
    public string FullActionCallbackUrl => $"{ServerUrl.TrimEnd('/')}/{ActionCallbackEndpoint.TrimStart('/')}";

    // === 服务器下发配置（不加 [ConfigItem]，不由用户编辑） ===

    // 设备唯一标识：首次访问时生成 GUID，持久化到 Preferences，握手时上报
    public string DeviceId
    {
        get
        {
            if (_deviceId == null)
            {
                _deviceId = Preferences.Default.Get(KeyDeviceId, string.Empty);
                if (string.IsNullOrEmpty(_deviceId))
                {
                    _deviceId = Guid.NewGuid().ToString("N");
                    Preferences.Default.Set(KeyDeviceId, _deviceId);
                }
            }
            return _deviceId;
        }
    }

    // 最近一次配置更新时间戳（毫秒），供 REQUEST_SYNC_CONFIG 携带
    public long ConfigLastModified
    {
        get => Preferences.Default.Get(KeyConfigLastModified, 0L);
        set => Preferences.Default.Set(KeyConfigLastModified, value);
    }

    // 历史同步分页大小（用户可在设置页修改）
    [ConfigItem("历史同步分页大小", "每次向服务器请求历史记录时的分页数量，默认 100")]
    public int HistoryPageSize
    {
        get => Preferences.Default.Get("history_page_size", 100);
        set => Preferences.Default.Set("history_page_size", value);
    }

    // 最近一次完整同步成功的最大 updated_at（毫秒），作为下次增量同步的游标
    public long LastSyncUpdatedAt
    {
        get => Preferences.Default.Get("last_sync_updated_at", 0L);
        set => Preferences.Default.Set("last_sync_updated_at", value);
    }

    // 服务器远端开关：是否启用追踪功能
    public bool IsTrackingEnabled
    {
        get => Preferences.Default.Get(KeyIsTrackingEnabled, DefaultIsTrackingEnabled);
        set => Preferences.Default.Set(KeyIsTrackingEnabled, value);
    }

    // 服务器远端参数：距离阈值（米）
    public double DistanceThreshold
    {
        get => Preferences.Default.Get(KeyDistanceThreshold, DefaultDistanceThreshold);
        set => Preferences.Default.Set(KeyDistanceThreshold, value);
    }

    // 服务器远端：是否显示累计访客数
    public bool ShowTotalVisitors
    {
        get => Preferences.Default.Get("show_total_visitors", false);
        set => Preferences.Default.Set("show_total_visitors", value);
    }

    // 服务器远端：累计访客数（指纹数）
    public int TotalVisitors
    {
        get => Preferences.Default.Get("total_visitors", 0);
        set => Preferences.Default.Set("total_visitors", value);
    }

    // 服务器远端：评论页是否展示历史评论列表
    public bool ShowPastComments
    {
        get => Preferences.Default.Get("show_past_comments", true);
        set => Preferences.Default.Set("show_past_comments", value);
    }

    // 服务器远端：历史评论是否显示该指纹全部记录下的留言
    public bool ShowAllHistory
    {
        get => Preferences.Default.Get("show_all_history", false);
        set => Preferences.Default.Set("show_all_history", value);
    }

    // FCM Token：由 PushReceiverService.OnNewToken 写入，SignalRService 握手时携带上报
    public string FcmToken
    {
        get => Preferences.Default.Get(KeyFcmToken, string.Empty);
        set => Preferences.Default.Set(KeyFcmToken, value);
    }
}