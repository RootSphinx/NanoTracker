using System.Collections.ObjectModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using NanoStarControl.Core;
using NanoStarControl.Messages;
#if ANDROID
using NanoStarControl.Platforms.Android;
#endif
using NanoStarControl.Services;
using NanoStarControl.Views;

namespace NanoStarControl.ViewModels;

public partial class DashboardViewModel : ObservableObject, IRecipient<GuardServiceStateMessage>
{
    private readonly PermissionService _permissionService;
    private readonly SignalRService _signalRService;
    private readonly DatabaseService _databaseService;

    [ObservableProperty]
    private string systemStatus = "系统就绪";

    [ObservableProperty]
    private bool isGuardRunning;

    [ObservableProperty]
    private string guardToggleLabel = "开启守护";

    [ObservableProperty]
    private Color guardButtonColor = Color.FromArgb("#4CAF50");

    public ObservableCollection<ModuleItem> Modules { get; } = new();

    public DashboardViewModel(PermissionService permissionService, SignalRService signalRService, DatabaseService databaseService)
    {
        _permissionService = permissionService;
        _signalRService = signalRService;
        _databaseService = databaseService;

        LoadModulesViaReflection();

        // 订阅 MainGuardService 广播的真实生命周期
        WeakReferenceMessenger.Default.Register(this);
    }

    public void Receive(GuardServiceStateMessage message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            IsGuardRunning = message.Value;
            GuardToggleLabel = message.Value ? "关闭守护" : "开启守护";
            GuardButtonColor = message.Value ? Color.FromArgb("#E53935") : Color.FromArgb("#4CAF50");
            SystemStatus = message.Value ? "守护运行中" : "守护已停止";
        });
    }

    [RelayCommand]
    private async Task ToggleGuardAsync()
    {
        if (IsGuardRunning)
        {
            // 关闭守护：停止 Android Service
            StopGuardService();
            IsGuardRunning = false;
            GuardToggleLabel = "开启守护";
            GuardButtonColor = Color.FromArgb("#4CAF50");
            SystemStatus = "守护已手动停止";
            return;
        }

        // === 开启守护的三段式流程 ===

        // 第 1 段：前台权限（定位 + 通知）
        bool fgGranted = await _permissionService.RequestForegroundPermissionsAsync();
        if (!fgGranted)
        {
            await Shell.Current.DisplayAlert("权限不足", "定位和通知权限是守护运行的必要条件，请在设置中授权。", "确定");
            return;
        }

        // 第 2 段：电池优化白名单引导（图文教育 + 柔性跳转）
#if ANDROID
        if (!BatteryOptimizationHelper.IsIgnoringBatteryOptimizations(Android.App.Application.Context))
        {
            bool userAgreed = await Shell.Current.DisplayAlert(
                "保持后台连接",
                "为防止手机休眠后断线，建议将本 App 加入电池优化白名单。\n\n点击「去设置」后，在列表中找到本 App，选择「无限制」。",
                "去设置",
                "跳过");

            if (userAgreed)
            {
                BatteryOptimizationHelper.OpenBatteryOptimizationSettings(Android.App.Application.Context);
                // 给用户时间操作，等待返回
                await Task.Delay(500);
            }
        }
#endif

        // 第 3 段：后台定位权限（自定义 Rationale 后再申请）
        bool hasBg = await _permissionService.HasBackgroundLocationPermissionAsync();
        if (!hasBg)
        {
            bool userAgreed = await Shell.Current.DisplayAlert(
                "后台定位授权",
                "为确保在后台也能获取位置，需要「始终允许」定位权限。\n\n点击下一步后，系统将弹出权限对话框。",
                "下一步",
                "暂不开启");

            if (userAgreed)
            {
                await _permissionService.RequestBackgroundLocationAsync();
            }
        }

        // 启动守护 Service
        StartGuardService();
        IsGuardRunning = true;
        GuardToggleLabel = "关闭守护";
        GuardButtonColor = Color.FromArgb("#E53935");
        SystemStatus = "守护启动中...";

        // 同时发起配置同步请求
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
        catch { }
    }

#if ANDROID
    private void StartGuardService()
    {
        var context = Android.App.Application.Context;
        var intent = new Android.Content.Intent(context, typeof(MainGuardService));
        context.StartForegroundService(intent);
    }

    private void StopGuardService()
    {
        var context = Android.App.Application.Context;
        var intent = new Android.Content.Intent(context, typeof(MainGuardService));
        context.StopService(intent);
    }
#else
    private void StartGuardService() { }
    private void StopGuardService() { }
#endif

    private void LoadModulesViaReflection()
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        var moduleTypes = assembly.GetTypes()
            .Select(t => t.GetCustomAttribute<AppModuleAttribute>())
            .Where(attr => attr != null && !attr.IsHome && attr.ShowOnDashboard)
            .OrderBy(attr => attr!.Order);

        foreach (var attr in moduleTypes)
        {
            Modules.Add(new ModuleItem(attr!.Name, attr.Icon, attr.Route));
        }
    }

    [RelayCommand]
    private async Task NavigateToModuleAsync(ModuleItem module)
    {
        if (module == null) return;
        await Shell.Current.GoToAsync(module.Route);
    }

    [RelayCommand]
    private async Task GoToSettingsAsync()
    {
        await Shell.Current.GoToAsync(nameof(SettingsPage));
    }
}
