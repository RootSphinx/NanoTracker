using System.Text.Json;

namespace NanoStarControl.Interfaces;

public interface IActionHandler
{
    string ActionName { get; }
    // 使用 JsonElement 实现 Zero-Allocation 解析
    Task<object?> ExecuteAsync(string requestId, JsonElement requestData);
}