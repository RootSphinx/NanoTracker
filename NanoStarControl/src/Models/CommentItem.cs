namespace NanoStarControl.Models;

/// <summary>
/// 评论条目（用于 JSON 序列化/反序列化）
/// </summary>
public class CommentItem
{
    public string Content { get; set; } = string.Empty;
    public long Timestamp { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
}
