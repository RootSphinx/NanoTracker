using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Microsoft.Maui;
using NanoStarControl.Platforms.Android;

namespace NanoStarControl;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private const int RequestCodePermissions = 100;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        RequestRuntimePermissionsIfNeeded();
    }

    /// <summary>
    /// Android 13+ 首次启动时弹出系统权限对话框。
    /// 后台定位权限由 MainGuardService 通过设置页引导（需要用户可见的理由说明）。
    /// </summary>
    private void RequestRuntimePermissionsIfNeeded()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.Tiramisu)
            return;

        var needed = new List<string>();

        if (ContextCompat.CheckSelfPermission(this, PermissionHelper.PostNotifications)
            != Android.Content.PM.Permission.Granted)
        {
            needed.Add(PermissionHelper.PostNotifications);
        }

        if (ContextCompat.CheckSelfPermission(this, PermissionHelper.FineLocation)
            != Android.Content.PM.Permission.Granted)
        {
            needed.Add(PermissionHelper.FineLocation);
        }

        if (needed.Count > 0)
        {
            ActivityCompat.RequestPermissions(this, needed.ToArray(), RequestCodePermissions);
        }
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);

        if (requestCode == RequestCodePermissions)
        {
            for (int i = 0; i < permissions.Length; i++)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[MainActivity] 权限 {permissions[i]}: {(grantResults[i] == Permission.Granted ? "已授权" : "已拒绝")}");
            }
        }
    }
}
