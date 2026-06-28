using Microsoft.Maui.ApplicationModel;

namespace NanoStarControl.Services;

/// <summary>
/// 声明式权限中心：按需触发，剥离启动期弹窗。
/// 严格遵循 Android 11+ 分级模型：前台定位 → 自定义 Rationale → 后台定位。
/// </summary>
public class PermissionService
{
    /// <summary>
    /// 申请前台定位 + 通知权限（守护启动的第一步）
    /// </summary>
    public async Task<bool> RequestForegroundPermissionsAsync()
    {
        // 通知权限（Android 13+）
        var notifyStatus = await Permissions.CheckStatusAsync<Permissions.PostNotifications>();
        if (notifyStatus != PermissionStatus.Granted)
        {
            notifyStatus = await Permissions.RequestAsync<Permissions.PostNotifications>();
        }

        // 精确定位
        var locationStatus = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
        if (locationStatus != PermissionStatus.Granted)
        {
            locationStatus = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        }

        return notifyStatus == PermissionStatus.Granted &&
               locationStatus == PermissionStatus.Granted;
    }

    /// <summary>
    /// 检查是否已持有后台定位权限
    /// </summary>
    public async Task<bool> HasBackgroundLocationPermissionAsync()
    {
        var status = await Permissions.CheckStatusAsync<Permissions.LocationAlways>();
        return status == PermissionStatus.Granted;
    }

    /// <summary>
    /// 申请后台定位权限。
    /// 调用前应先展示自定义 Rationale UI 向用户解释为什么需要此权限。
    /// </summary>
    public async Task<bool> RequestBackgroundLocationAsync()
    {
        // 先确保已有前台定位
        var fgStatus = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
        if (fgStatus != PermissionStatus.Granted)
        {
            fgStatus = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            if (fgStatus != PermissionStatus.Granted)
                return false;
        }

        // 再申请后台定位
        var bgStatus = await Permissions.RequestAsync<Permissions.LocationAlways>();
        return bgStatus == PermissionStatus.Granted;
    }
}
