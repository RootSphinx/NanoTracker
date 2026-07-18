using System.Text.Json;
using SQLite;

namespace NanoStarControl.Models;

[Table("VisitorRecords")]
public class VisitorRecord
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed(Unique = true)]
    public string RequestId { get; set; } = string.Empty;

    public string IpAddress { get; set; } = string.Empty;

    public double Distance { get; set; }

    public long Timestamp { get; set; }

    public long UpdatedAt { get; set; }

    public string Status { get; set; } = "unknown_error";

    public string Comment { get; set; } = string.Empty;

    public double? VisitorLatitude { get; set; }

    public double? VisitorLongitude { get; set; }

    public double? DeviceLatitude { get; set; }

    public double? DeviceLongitude { get; set; }

    public string VisitorAddress { get; set; } = string.Empty;

    public string DeviceAddress { get; set; } = string.Empty;

    // 新增：服务端分配的指纹序号
    public int FingerprintIndex { get; set; }

    // 新增：评论 JSON 数组，存储 [{"content":"...","timestamp":123,"created_at":"..."}]
    public string CommentsJson { get; set; } = "[]";

    [Ignore]
    public List<CommentItem> Comments
    {
        get => JsonSerializer.Deserialize<List<CommentItem>>(CommentsJson ?? "[]") ?? [];
        set => CommentsJson = JsonSerializer.Serialize(value ?? []);
    }
}
