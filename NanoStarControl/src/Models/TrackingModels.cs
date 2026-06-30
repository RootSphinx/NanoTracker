using Microsoft.Maui.Graphics;

namespace NanoStarControl.Models;

// 使用 readonly record struct 保证值类型的极致性能与不可变性
public readonly record struct TrackingRecord(
    string RequestId,
    string IpAddress,
    double Distance,
    string TimeString,
    bool IsSuccess,
    string Comment,
    double? VisitorLatitude,
    double? VisitorLongitude,
    string VisitorAddress,
    double? DeviceLatitude,
    double? DeviceLongitude,
    string DeviceAddress)
{
    public readonly string CoordinatesSummary =>
        $"访客:{VisitorLatitude:F4},{VisitorLongitude:F4} 设备:{DeviceLatitude:F4},{DeviceLongitude:F4}";

    public readonly string StatusIcon => IsSuccess ? "✅" : "❌";

    public readonly Color StatusColor => IsSuccess
        ? Color.FromArgb("#4CAF50")
        : Color.FromArgb("#F44336");
}

// 供 CollectionView 分组使用的包裹类
public class RecordGroup : List<TrackingRecord>
{
    public string GroupName { get; private set; }
    
    public RecordGroup(string name, List<TrackingRecord> records) : base(records)
    {
        GroupName = name;
    }
}