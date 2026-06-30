using Microsoft.AspNetCore.SignalR.Client;
using NanoStarControl.Core;
using NanoStarControl.Services;
using NanoStarControl.ViewModels;

namespace NanoStarControl.Views;

[AppModule("控制台主页", "home_icon.png", nameof(DashboardPage), isHome: true, showInDrawer: true,order:1)]
public partial class DashboardPage : ContentPage
{
    private readonly DashboardViewModel _viewModel;
    private readonly SignalRService _signalRService;
    private readonly DatabaseService _databaseService;

    public DashboardPage(DashboardViewModel viewModel, SignalRService signalRService, DatabaseService databaseService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _signalRService = signalRService;
        _databaseService = databaseService;
        BindingContext = _viewModel;
    }

    private bool _firstAppearing = true;

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // 首次进入页面时自动建立 SignalR 连接（后续重连由 WithAutomaticReconnect 自动处理）
        if (_firstAppearing)
        {
            _firstAppearing = false;

            if (_signalRService.CurrentState != HubConnectionState.Connected
                && _signalRService.CurrentState != HubConnectionState.Reconnecting)
            {
                var appConfig = IPlatformApplication.Current!.Services.GetRequiredService<AppConfig>();
                LogService.Info("Dashboard: 首次加载，主动发起 SignalR 连接...");
                try
                {
                    await _signalRService.StartAsync(appConfig.ServerUrl, appConfig.Token);
                    // StartAsync 成功后已内部调用 ReportCapabilitiesAsync + RequestConfigSyncAsync
                    return;
                }
                catch (Exception ex)
                {
                    LogService.Error(ex, "Dashboard auto-connect failed");
                }
            }
            else
            {
                LogService.Info($"Dashboard: SignalR 已处于 {_signalRService.CurrentState}，跳过连接");
            }
        }

        // 非首次进入：向服务器请求最新配置
        try
        {
            long lastModified = await _databaseService.GetLastRecordTimestampAsync();
            await _signalRService.SendToServerAsync(new
            {
                action = "REQUEST_SYNC_CONFIG",
                request_id = $"req_sync_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                last_modified = lastModified,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }
        catch (Exception ex)
        {
            LogService.Warn($"Dashboard sync config request failed: {ex.Message}");
        }
    }
}