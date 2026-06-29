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

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // 每次进入主页时向服务器请求最新配置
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