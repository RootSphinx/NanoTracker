using SQLite;
using NanoStarControl.Models;

namespace NanoStarControl.Services;

public class DatabaseService
{
    private SQLiteAsyncConnection? _database;

    private async Task InitAsync()
    {
        if (_database is not null)
            return;

        // 数据库文件存储在设备的本地应用数据目录中
        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "NanoStarDaemon.db3");
        _database = new SQLiteAsyncConnection(dbPath);

        // 迁移：VisitorRecord 结构变更，删表重建
        await MigrateVisitorRecordTable();

        await _database.CreateTableAsync<AppLog>();
    }

    /// <summary>
    /// VisitorRecord 结构变更（IsSuccess bool → Status string），删表重建
    /// </summary>
    private async Task MigrateVisitorRecordTable()
    {
        try
        {
            // 尝试读取旧表，如果结构不匹配会抛异常
            await _database!.Table<VisitorRecord>().ToListAsync();
            // 无异常说明表结构已是最新，无需迁移
        }
        catch (SQLiteException)
        {
            // 表不存在或结构不匹配 → 删表重建
            LogService.Info("DatabaseService: VisitorRecord 表结构变更，删除重建...");
            try { await _database!.DropTableAsync<VisitorRecord>(); } catch { /* 表可能不存在 */ }
        }

        await _database!.CreateTableAsync<VisitorRecord>();
    }

    public async Task InsertRecordAsync(VisitorRecord record)
    {
        await InitAsync();
        
        try
        {
            /*try
            {
                await _database!.InsertAsync(record);
            }
            catch (AggregateException ex)
            {
                if (ex.InnerException is not null)
                    throw ex.InnerException;
                LogService.Error(ex, "DatabaseService: InsertRecordAsync");
                throw;
            }*/
            await _database!.InsertAsync(record);
        }
        catch (SQLiteException ex) when (ex.Message.Contains("Constraint")||(ex.Message.Contains("constraint")))
        {
            // RequestId 重复 → 更新可变字段（评论、状态、评论列表、更新时间）
            // 坐标、距离等不可变字段保留原值
            var updates = new List<string>();
            var args = new List<object>();

            if (!string.IsNullOrEmpty(record.Comment))
            {
                updates.Add("Comment = ?");
                args.Add(record.Comment);
            }
            if (!string.IsNullOrEmpty(record.Status) && record.Status != "unknown_error")
            {
                updates.Add("Status = ?");
                args.Add(record.Status);
            }
            if (!string.IsNullOrEmpty(record.CommentsJson) && record.CommentsJson != "[]")
            {
                updates.Add("CommentsJson = ?");
                args.Add(record.CommentsJson);
            }
            if (record.UpdatedAt > 0)
            {
                updates.Add("UpdatedAt = ?");
                args.Add(record.UpdatedAt);
            }

            if (updates.Count > 0)
            {
                args.Add(record.RequestId);
                await _database!.ExecuteAsync(
                    $"UPDATE VisitorRecords SET {string.Join(", ", updates)} WHERE RequestId = ?",
                    args.ToArray());
            }
        }
    }

    public async Task<List<VisitorRecord>> GetAllRecordsDescAsync()
    {
        await InitAsync();
        // 按时间倒序查询所有记录
        return await _database!.Table<VisitorRecord>().OrderByDescending(x => x.Timestamp).ToListAsync();
    }
    // 追加两个方法：
    public async Task InsertLogAsync(string level, string message, string stackTrace = "")
    {
        await InitAsync();
        var log = new AppLog
        {
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Level = level,
            Message = message,
            StackTrace = stackTrace
        };
        await _database!.InsertAsync(log);
    }

    public async Task<List<AppLog>> GetLogsDescAsync(int limit = 100)
    {
        await InitAsync();
        return await _database!.Table<AppLog>().OrderByDescending(x => x.Timestamp).Take(limit).ToListAsync();
    }

    public async Task<int> ClearLogsAsync()
    {
        await InitAsync();
        return await _database!.DeleteAllAsync<AppLog>();
    }

    // 返回 VisitorRecords 表中最新的 Timestamp，空表返回 0
    public async Task<long> GetLastRecordTimestampAsync()
    {
        await InitAsync();
        var last = await _database!
            .Table<VisitorRecord>()
            .OrderByDescending(x => x.Timestamp)
            .FirstOrDefaultAsync();
        return last?.Timestamp ?? 0L;
    }

    // 通过 RequestId 查询单条记录
    public async Task<VisitorRecord?> GetRecordByRequestIdAsync(string requestId)
    {
        await InitAsync();
        return await _database!
            .Table<VisitorRecord>()
            .Where(r => r.RequestId == requestId)
            .FirstOrDefaultAsync();
    }

    // 通过 FingerprintIndex 查询同一指纹的过往记录
    public async Task<List<VisitorRecord>> GetPastRecordsByFingerprintIndexAsync(int fingerprintIndex, string? excludeRequestId = null)
    {
        await InitAsync();
        var query = _database!
            .Table<VisitorRecord>()
            .Where(r => r.FingerprintIndex == fingerprintIndex);

        if (!string.IsNullOrEmpty(excludeRequestId))
            query = query.Where(r => r.RequestId != excludeRequestId);

        return await query.OrderByDescending(r => r.Timestamp).ToListAsync();
    }

    // 批量插入/更新：逐条 InsertRecordAsync，自动处理新增和更新
    public async Task<int> InsertRecordsBulkAsync(List<VisitorRecord> records)
    {
        await InitAsync();
        int successCount = 0;
        foreach (var record in records)
        {
            await InsertRecordAsync(record);
            successCount++;
        }
        return successCount;
    }
}