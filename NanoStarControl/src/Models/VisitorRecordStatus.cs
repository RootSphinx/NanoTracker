using System.ComponentModel.DataAnnotations;

namespace NanoStarControl.Models;

/// <summary>
/// 访客记录验证状态，直接映射后端 VisitorRecordStatus 枚举的 snake_case 字符串值
/// </summary>
public enum VisitorRecordStatus
{
    [Display(Name = "成功")]
    Success = 0,        // "success"

    [Display(Name = "设备未上线")]
    DeviceOffline,      // "device_offline"

    [Display(Name = "未获取到访客位置")]
    VisitorLocationMissing, // "visitor_location_missing"

    [Display(Name = "未获取到主机位置")]
    HostLocationMissing,    // "host_location_missing"

    [Display(Name = "设备距离过远")]
    DeviceTooFar,       // "device_too_far"

    [Display(Name = "未知错误")]
    UnknownError,       // "unknown_error"
}

/// <summary>
/// VisitorRecordStatus 扩展方法
/// </summary>
public static class VisitorRecordStatusExtensions
{
    /// <summary>
    /// 将枚举转为后端 snake_case 字符串
    /// </summary>
    public static string ToSnakeCase(this VisitorRecordStatus status) => status switch
    {
        VisitorRecordStatus.Success => "success",
        VisitorRecordStatus.DeviceOffline => "device_offline",
        VisitorRecordStatus.VisitorLocationMissing => "visitor_location_missing",
        VisitorRecordStatus.HostLocationMissing => "host_location_missing",
        VisitorRecordStatus.DeviceTooFar => "device_too_far",
        VisitorRecordStatus.UnknownError => "unknown_error",
        _ => "unknown_error",
    };

    /// <summary>
    /// 从后端 snake_case 字符串解析为枚举
    /// </summary>
    public static VisitorRecordStatus FromSnakeCase(string? value) => value switch
    {
        "success" => VisitorRecordStatus.Success,
        "device_offline" => VisitorRecordStatus.DeviceOffline,
        "visitor_location_missing" => VisitorRecordStatus.VisitorLocationMissing,
        "host_location_missing" => VisitorRecordStatus.HostLocationMissing,
        "device_too_far" => VisitorRecordStatus.DeviceTooFar,
        "unknown_error" => VisitorRecordStatus.UnknownError,
        _ => VisitorRecordStatus.UnknownError,
    };

    /// <summary>
    /// 获取中文显示名
    /// </summary>
    public static string ToDisplayName(this VisitorRecordStatus status) => status switch
    {
        VisitorRecordStatus.Success => "成功",
        VisitorRecordStatus.DeviceOffline => "设备未上线",
        VisitorRecordStatus.VisitorLocationMissing => "未获取到访客位置",
        VisitorRecordStatus.HostLocationMissing => "未获取到主机位置",
        VisitorRecordStatus.DeviceTooFar => "设备距离过远",
        VisitorRecordStatus.UnknownError => "未知错误",
        _ => "未知错误",
    };

    /// <summary>
    /// 是否成功
    /// </summary>
    public static bool IsSuccessStatus(this VisitorRecordStatus status) => status == VisitorRecordStatus.Success;
}