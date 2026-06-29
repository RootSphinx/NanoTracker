using SQLite;

namespace NanoStarControl.Models;

[Table("VisitorRecords")]
public class VisitorRecord
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed(Unique = true)] // 确保 RequestId 唯一，防止重复插入
    public string RequestId { get; set; } = string.Empty;

    public string IpAddress { get; set; } = string.Empty;
    
    public double Distance { get; set; }
    
    public long Timestamp { get; set; } // 存储 Unix 时间戳
    
    public bool IsSuccess { get; set; }

    public string Comment { get; set; } = string.Empty;
}