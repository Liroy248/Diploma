// ================================================================
//  SessionStore.cs — зберігання сесій в пам'яті
// ================================================================

namespace ToxicBot;

public class ChatSession
{
    public long ChatId { get; set; }
    public int? UserID { get; set; }   // null якщо не авторизований
    public string? UserName { get; set; }
    public string? FirstName { get; set; }
    public bool IsAuth => UserID.HasValue;

    // Історія для AI (останні 20 повідомлень)
    public List<SessionMessage> History { get; set; } = new();
    public DateTime LastActivity { get; set; } = DateTime.Now;
}

public record SessionMessage(string Role, string Content);

public class SessionStore
{
    private readonly Dictionary<long, ChatSession> _sessions = new();
    private readonly object _lock = new();

    public ChatSession GetOrCreate(long chatId)
    {
        lock (_lock)
        {
            if (!_sessions.TryGetValue(chatId, out var session))
            {
                session = new ChatSession { ChatId = chatId };
                _sessions[chatId] = session;
            }
            session.LastActivity = DateTime.Now;
            return session;
        }
    }

    public void Set(long chatId, ChatSession session)
    {
        lock (_lock)
        {
            _sessions[chatId] = session;
        }
    }

    public ChatSession? Get(long chatId)
    {
        lock (_lock)
        {
            return _sessions.GetValueOrDefault(chatId);
        }
    }

    // Очищення старих сесій (старіше 24 год)
    public void Cleanup()
    {
        lock (_lock)
        {
            var old = _sessions
                .Where(kv => DateTime.Now - kv.Value.LastActivity > TimeSpan.FromHours(24))
                .Select(kv => kv.Key)
                .ToList();
            foreach (var key in old)
                _sessions.Remove(key);
        }
    }
}