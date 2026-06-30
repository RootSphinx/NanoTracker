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

        // 首次进入：获取 IP + GPS 位置
        if (_firstAppearing)
        {
            _firstAppearing = false;
            if (_viewModel.RefreshLocationCommand.CanExecute(null))
                _viewModel.RefreshLocationCommand.Execute(null);
        }

        // 先同步服务器遗漏/更新数据，完成后再刷新本地列表
        await _dataSyncService.SyncHistoricalDataAsync("tracking");

        if (_viewModel.LoadRealDataCommand.CanExecute(null))
            await _viewModel.LoadRealDataCommand.ExecuteAsync(null);
    }
}