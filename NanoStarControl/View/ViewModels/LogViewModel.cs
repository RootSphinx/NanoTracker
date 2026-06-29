using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NanoStarControl.Models;
using NanoStarControl.Services;

namespace NanoStarControl.ViewModels;

public partial class LogViewModel : ObservableObject
{
    private readonly DatabaseService _databaseService;

    // 弃用 ObservableCollection：每 Add 一次就触发一次 ListView 重排，N 条卡 N 次
    // 改用普通 List + OnPropertyChanged 通知 —— 整体替换，只排一次
    private List<AppLog> _logs = [];
    public List<AppLog> Logs
    {
        get => _logs;
        set => SetProperty(ref _logs, value);
    }

    [ObservableProperty]
    private string countLabel = "加载中...";

    [ObservableProperty]
    private bool isClearEnabled;

    public LogViewModel(DatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    [RelayCommand]
    private async Task LoadLogsAsync()
    {
        await Task.Delay(200);

        // 整条查询 → 加工 → 赋值全在后台，最后一行 SetProperty 才触发 UI 刷新一次
        var dbLogs = await _databaseService.GetLogsDescAsync().ConfigureAwait(false);
        var list = dbLogs.ToList(); // 脱离 SQLite context

        var count = list.Count;
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            Logs = list;
            RefreshCount(count);
        });
    }

    [RelayCommand]
    private async Task ClearLogsAsync()
    {
        IsClearEnabled = false;
        int deleted = await _databaseService.ClearLogsAsync();

        Logs = [];
        RefreshCount(0);

        LogService.Info($"用户清除了 {deleted} 条日志");
    }

    private void RefreshCount(int count)
    {
        CountLabel = count > 0
            ? $"共 {count} 条记录"
            : "暂无记录";
        IsClearEnabled = count > 0;
    }
}