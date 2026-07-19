using NanoStarControl.Core;
using NanoStarControl.Services;
using NanoStarControl.ViewModels;

namespace NanoStarControl.Views;
[AppModule("追踪器", "track_icon.png", nameof(TrackingPage),showInDrawer: true,order:2)]
public partial class TrackingPage : ContentPage
{
    private readonly TrackingViewModel _viewModel;
    private readonly DataSyncService _dataSyncService;
    private bool _firstAppearing = true;

    public TrackingPage(TrackingViewModel viewModel, DataSyncService dataSyncService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _dataSyncService = dataSyncService;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        _viewModel.StartLastSyncTimer();

        if (_firstAppearing)
        {
            _firstAppearing = false;

            // 首次进入：获取 IP + GPS 位置
            if (_viewModel.RefreshLocationCommand.CanExecute(null))
                _viewModel.RefreshLocationCommand.Execute(null);

            // 首次进入：同步服务器数据并刷新本地列表
            await _dataSyncService.SyncHistoricalDataAsync("tracking");

            if (_viewModel.LoadRealDataCommand.CanExecute(null))
                await _viewModel.LoadRealDataCommand.ExecuteAsync(null);
        }
        // 从详情页返回时不再重复同步和刷新，避免 UI 闪烁
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.StopLastSyncTimer();
    }
}
