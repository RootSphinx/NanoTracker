using Android.Content;
using Android.OS;
using Android.Provider;

namespace NanoStarControl.Platforms.Android;

/// <summary>
/// 电池优化白名单引导。
/// 绝不使用 ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS，
/// 只通过 ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS 跳转系统总列表页。
/// </summary>
public static class BatteryOptimizationHelper
{
    /// <summary>
    /// 检测当前应用是否已在电池优化白名单中
    /// </summary>
    public static bool IsIgnoringBatteryOptimizations(Context context)
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
        {
            var powerManager = (PowerManager?)context.GetSystemService(Context.PowerService);
            return powerManager?.IsIgnoringBatteryOptimizations(context.PackageName!) ?? false;
        }
        return true; // API < 23 不需要白名单
    }

    /// <summary>
    /// 跳转到系统电池优化总列表页，引导用户手动关闭对本 App 的优化
    /// </summary>
    public static void OpenBatteryOptimizationSettings(Context context)
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.M) return;

        var intent = new Intent(Settings.ActionIgnoreBatteryOptimizationSettings);
        intent.AddFlags(ActivityFlags.NewTask);
        context.StartActivity(intent);
    }
}
