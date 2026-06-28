using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using AndroidX.Core.Content;

namespace NanoStarControl;

/// <summary>
/// Android 运行时权限工具类。
/// 按 API 级别判断哪些权限需要运行时动态申请，并提供跳转系统设置的兜底方案。
/// </summary>
public static class PermissionHelper
{
    // Android 13+ (API 33) 通知权限
    public const string PostNotifications = "android.permission.POST_NOTIFICATIONS";

    // 定位权限
    public const string FineLocation = "android.permission.ACCESS_FINE_LOCATION";
    public const string BackgroundLocation = "android.permission.ACCESS_BACKGROUND_LOCATION";

    /// <summary>
    /// 检查前台服务所需的所有运行时权限是否已授予。
    /// - POST_NOTIFICATIONS：仅在 API 33+ 需要运行时检查
    /// - FINE_LOCATION：所有版本需要运行时检查
    /// - BACKGROUND_LOCATION：仅在 API 29+ (Android 10) 需要单独运行时检查
    /// </summary>
    public static bool AreAllRequiredPermissionsGranted(Context context)
    {
        // POST_NOTIFICATIONS 仅在 Android 13+ 需要运行时授权
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
        {
            if (ContextCompat.CheckSelfPermission(context, PostNotifications)
                != Permission.Granted)
            {
                return false;
            }
        }

        // 精确定位始终需要
        if (ContextCompat.CheckSelfPermission(context, FineLocation)
            != Permission.Granted)
        {
            return false;
        }

        // 后台定位仅在 Android 10+ 需要单独授权
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
        {
            if (ContextCompat.CheckSelfPermission(context, BackgroundLocation)
                != Permission.Granted)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 打开系统「应用详情」设置页，引导用户手动授予权限。
    /// 适用于从 Service 上下文调用（无法弹出系统权限对话框的场景）。
    /// </summary>
    public static void OpenAppSettings(Context context)
    {
        var intent = new Intent(Settings.ActionApplicationDetailsSettings);
        intent.SetData(Android.Net.Uri.Parse($"package:{context.PackageName}"));
        intent.AddFlags(ActivityFlags.NewTask);
        context.StartActivity(intent);
    }
}
