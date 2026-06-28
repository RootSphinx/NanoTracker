using System.Diagnostics;
using System.Text.Json;
using NanoStarControl.Interfaces;

namespace NanoStarControl.Core;

public class MessageRouter
{
    private readonly Dictionary<string, IActionHandler> _handlerMap;

    public MessageRouter(IEnumerable<IActionHandler> handlers)
    {
        _handlerMap = new Dictionary<string, IActionHandler>(StringComparer.OrdinalIgnoreCase);

        foreach (var handler in handlers)
        {
            // 重复 ActionName 时保留首个注册，后续同名 handler 通过 Debug 记录警告
            if (!_handlerMap.TryAdd(handler.ActionName, handler))
            {
                Debug.WriteLine($"[MessageRouter] 重复的 ActionName 已忽略: {handler.ActionName}");
            }
        }
    }

    // 返回所有已注册的 Action 名称，供 SignalRService 握手时报告活跃模块清单
    public IReadOnlyList<string> GetRegisteredActions()
        => _handlerMap.Keys.ToList().AsReadOnly();

    public async Task<object?> RouteMessageAsync(string jsonPayload)
    {
        try
        {
            using var document = JsonDocument.Parse(jsonPayload);
            var root = document.RootElement;

            if (!root.TryGetProperty("action", out var actionElement) ||
                !root.TryGetProperty("request_id", out var requestIdElement))
            {
                return new { error = "Invalid payload format" };
            }

            string action = actionElement.GetString()!;
            string requestId = requestIdElement.GetString()!;

            // O(1) 字典查找，大小写不敏感
            if (_handlerMap.TryGetValue(action, out var handler))
            {
                return await handler.ExecuteAsync(requestId, root);
            }

            return new { error = $"Unknown action: {action}" };
        }
        catch (Exception ex)
        {
            // 记录日志，但不抛出异常导致进程崩溃
            return new { error = "Execution failed", details = ex.Message };
        }
    }
}
