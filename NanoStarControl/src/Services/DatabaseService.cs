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
        
        // 自动建表
        await _database.CreateTableAsync<VisitorRecord>();
        await _database.CreateTableAsync<AppLog>();
    }

    public async Task InsertRecordAsync(VisitorRecord record)
    {
        await InitAsync();
        try
        {
            await _database!.InsertAsync(record);
        }
        catch (SQLiteException ex) when (ex.Message.Contains("Constraint"))
        {
            // RequestId 重复 → 仅更新评论字段（保留原有坐标、距离等数据）
            if (!string.IsNullOrEmpty(record.Comment))
            {
                await _database!.ExecuteAsync(
                    "UPDATE VisitorRecords SET Comment = ? WHERE RequestId = ?",
                    record.Comment, record.RequestId);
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

    // 批量插入，遇约束冲突回退逐条插入跳过重复
    public async Task<int> InsertRecordsBulkAsync(List<VisitorRecord> records)
    {
        await InitAsync();
        try
        {
            return await _database!.InsertAllAsync(records, runInTransaction: true);
        }
        catch (SQLiteException)
        {
            int successCount = 0;
            foreach (var record in records)
            {
                try
                {
                    await _database!.InsertAsync(record);
                    successCount++;
                }
                catch (SQLiteException ex) when (ex.Message.Contains("Constraint"))
                {
                    // 跳过重复记录（RequestId 唯一索引冲突）
                }
            }
            return successCount;
        }
    }
}