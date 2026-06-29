using NanoStarControl.Core;
using NanoStarControl.ViewModels;

namespace NanoStarControl.Views;

// 打上反射标签！它会自动出现在首页，路由自动注册。
[AppModule("系统日志", "log_icon.png", nameof(LogPage), showInDrawer: true)]
public partial class LogPage : ContentPage
{
    private readonly LogViewModel _viewModel;

    public LogPage(LogViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadLogsCommand.ExecuteAsync(null);
    }
}
