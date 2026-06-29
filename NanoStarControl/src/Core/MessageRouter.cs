using System.Text.Json;
using NanoStarControl.Interfaces;
using NanoStarControl.Services;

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
                LogService.Warn($"Duplicate ActionName ignored: {handler.ActionName}");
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

            LogService.Warn($"Unknown action received: {action}");
            return new { error = $"Unknown action: {action}" };
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "RouteMessageAsync execution failed");
            return new { error = "Execution failed", details = ex.Message };
        }
    }
}
