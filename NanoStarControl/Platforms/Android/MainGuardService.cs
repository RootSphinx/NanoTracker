using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using NanoStarControl.Messages;
using NanoStarControl.Platforms.Android;
using NanoStarControl.Services;
using Microsoft.Maui.Devices.Sensors;
using System.Net.Http.Json;
using Android.Graphics;

namespace NanoStarControl;

[Service(ForegroundServiceType = global::Android.Content.PM.ForegroundService.TypeLocation | global::Android.Content.PM.ForegroundService.TypeDataSync)]
public class MainGuardService : Service
{
    private SignalRService _signalRService;
    private AppConfig _appConfig;
    private Timer? _locationReportTimer;
    private HttpClient? _httpClient;

    public override void OnCreate()
    {
        base.OnCreate();
        _signalRService = Ioc.Default.GetService<SignalRService>()!;
        _appConfig = Ioc.Default.GetService<AppConfig>()!;
        _httpClient = new HttpClient();

        // 订阅 SignalR 连接状态变更，动态更新前台通知
        WeakReferenceMessenger.Default.Register<ConnectionStateMessage>(this, (r, m) =>
        {
            UpdateNotification(m.Value);
        });
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        CreateNotificationChannel();

        var notification = new NotificationCompat.Builder(this, "GuardChannel")
            .SetContentTitle("守护系统运行中")
            .SetContentText("通信已连接(oﾟvﾟ)ノ。")
            .SetSmallIcon(GetNotificationIcon())
            .SetPriority(NotificationCompat.PriorityMin)
            .Build();

        StartForeground(1001, notification);

        if (!PermissionHelper.AreAllRequiredPermissionsGranted(this))
        {
            PermissionHelper.OpenAppSettings(this);
            // 广播真实状态：因权限缺失未能启动
            WeakReferenceMessenger.Default.Send(new GuardServiceStateMessage(false));
            return StartCommandResult.Sticky;
        }

        // 启动 SignalR 长连接
        _ = _signalRService.StartAsync(_appConfig.ServerUrl, _appConfig.Token);

        // 启动周期性 HTTP 静默位置上报（每 60 秒一次，不依赖 WebSocket 状态）
        _locationReportTimer = new Timer(async _ =>
        {
            await ReportLocationViaHttpAsync();
        }, null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(60));

        // 广播真实状态：守护已启动
        WeakReferenceMessenger.Default.Send(new GuardServiceStateMessage(true));

        return StartCommandResult.Sticky;
    }

    private async Task ReportLocationViaHttpAsync()
    {
        try
        {
            var request = new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(5));
            var location = await Geolocation.Default.GetLocationAsync(request);

            if (location == null) return;

            var payload = new
            {
                action = "REPORT_LOCATION",
                request_id = $"loc_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                latitude = location.Latitude,
                longitude = location.Longitude,
                accuracy = location.Accuracy,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };

            var response = await _httpClient!.PostAsJsonAsync(_appConfig.FullReportLocationUrl, payload);
            if (!response.IsSuccessStatusCode)
            {
                LogService.Warn($"HTTP 位置上报失败，状态码: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            LogService.Warn($"Location HTTP report failed: {ex.Message}");
        }
    }

    public override void OnDestroy()
    {
        _locationReportTimer?.Dispose();
        _httpClient?.Dispose();
        _ = _signalRService.StopAsync();
        // 取消连接状态订阅
        WeakReferenceMessenger.Default.Unregister<ConnectionStateMessage>(this);
        // 广播真实状态：守护已停止（含被系统强杀场景）
        WeakReferenceMessenger.Default.Send(new GuardServiceStateMessage(false));
        base.OnDestroy();
    }

    public override IBinder? OnBind(Intent? intent) => null;

    private int GetNotificationIcon()
    {
        // 运行时按名称查找 drawable，绕过编译期 Resource 命名冲突
        int id = Resources!.GetIdentifier("notification_icon", "drawable", PackageName!);
        if (id != 0) return id;

        // 回退：尝试 mipmap 中的 appicon（完整图标）
        id = Resources!.GetIdentifier("appicon", "mipmap", PackageName!);
        if (id != 0) return id;

        // 最终回退：Android 系统默认图标
        return Android.Resource.Drawable.IcDialogInfo;
    }

    private void CreateNotificationChannel()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
        {
            var channel = new NotificationChannel("GuardChannel", "守护进程通道", NotificationImportance.Min)
            {
                Description = "用于保持 App 在后台存活"
            };
            var notificationManager = (NotificationManager)GetSystemService(NotificationService)!;
            notificationManager.CreateNotificationChannel(channel);
        }
    }

    /// <summary>
    /// 根据 SignalR 连接状态动态更新前台通知文字
    /// </summary>
    private void UpdateNotification(HubConnectionState state)
    {
        var statusText = state switch
        {
            HubConnectionState.Connected => "✅通信已连接(oﾟvﾟ)ノ。",
            HubConnectionState.Reconnecting => "⏳正在重连✈(꒪꒳꒪)✈......",
            HubConnectionState.Disconnected => "❌通信已断开o(TωT)o。",
            _ => "状态未知"
        };

        var notification = new NotificationCompat.Builder(this, "GuardChannel")
            .SetContentTitle("守护系统运行中")
            .SetContentText(statusText)
            .SetSmallIcon(GetNotificationIcon())
            .SetPriority(NotificationCompat.PriorityMin)
            .Build();

        var notificationManager = (NotificationManager)GetSystemService(NotificationService)!;
        notificationManager.Notify(1001, notification);
    }
}