using NanoStarControl.Core;
using NanoStarControl.Services;
using NanoStarControl.ViewModels;

namespace NanoStarControl.Views;
[AppModule("追踪器", "track_icon.png", nameof(TrackingPage),showInDrawer: true,order:2)]
public partial class TrackingPage : ContentPage
{
    private readonly TrackingViewModel _viewModel;
    private readonly DataSyncService _dataSyncService;

    public TrackingPage(TrackingViewModel viewModel, DataSyncService dataSyncService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _dataSyncService = dataSyncService;
        BindingContext = _viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // 第 1 步：从服务器拉取上次同步后遗漏的访客记录（填补离线通知造成的 SQLite 断层）
        Task.Run(async () => await _dataSyncService.SyncHistoricalDataAsync("tracking"));

        // 第 2 步：从本地 SQLite 加载最新数据刷新列表
        if (_viewModel.LoadRealDataCommand.CanExecute(null))
        {
            _viewModel.LoadRealDataCommand.Execute(null);
        }
    }
}