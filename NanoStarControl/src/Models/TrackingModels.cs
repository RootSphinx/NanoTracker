using Microsoft.Maui.Graphics;

namespace NanoStarControl.Models;

// 使用 readonly record struct 保证值类型的极致性能与不可变性
public readonly record struct TrackingRecord(
    string RequestId,
    string IpAddress,
    double Distance,
    string TimeString,
    string Status,
    string Comment,
    double? VisitorLatitude,
    double? VisitorLongitude,
    string VisitorAddress,
    double? DeviceLatitude,
    double? DeviceLongitude,
    string DeviceAddress,
    int FingerprintIndex,
    List<CommentItem> Comments)
{
    private readonly bool IsSuccess => Status == "success";

    public readonly string CoordinatesSummary =>
        $"访客:{VisitorLatitude:F4},{VisitorLongitude:F4} 设备:{DeviceLatitude:F4},{DeviceLongitude:F4}";

    public readonly string StatusIcon => IsSuccess ? "✅" : "❌";

    public readonly Color StatusColor => IsSuccess
        ? Color.FromArgb("#4CAF50")
        : Color.FromArgb("#F44336");

    /// <summary>
    /// 拼接所有评论，过长则截断加省略号
    /// </summary>
    public readonly string CommentsDisplay
    {
        get
        {
            if (Comments is null || Comments.Count == 0)
                return Comment;
            const int maxChars = 60;
            var combined = string.Join(" | ", Comments.Select(c => c.Content));
            if (combined.Length > maxChars)
                return combined[..maxChars] + "...";
            return combined;
        }
    }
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
