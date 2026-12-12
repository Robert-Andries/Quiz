using System.Collections.Concurrent;
using Quiz.DomainLayer.Entities;
using Quiz.DomainLayer.Interfaces;

namespace Quiz.PersistenceLayer;

/// <summary>
///     Keeps quiz sessions in process memory. Register it as a singleton. Sessions are lost when
///     the API restarts, and are not shared between several API instances.
/// </summary>
public class InMemoryQuizSessionRepository : IQuizSessionRepository
{
    private readonly ConcurrentDictionary<Guid, QuizSession> _sessions = new();
    private readonly TimeProvider _timeProvider;

    public InMemoryQuizSessionRepository() : this(TimeProvider.System)
    {
    }

    public InMemoryQuizSessionRepository(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public Task AddSession(QuizSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        RemoveExpiredSessions();
        if (!_sessions.TryAdd(session.Id, session))
            throw new InvalidOperationException($"A quiz session with id {session.Id} already exists.");
        return Task.CompletedTask;
    }

    public Task<QuizSession?> GetSession(Guid id)
    {
        if (!_sessions.TryGetValue(id, out var session))
            return Task.FromResult<QuizSession?>(null);

        if (session.IsExpired(_timeProvider.GetUtcNow()))
        {
            _sessions.TryRemove(id, out _);
            return Task.FromResult<QuizSession?>(null);
        }

        return Task.FromResult<QuizSession?>(session);
    }

    public Task<Statistics> SaveResultIfAbsent(Guid id, Statistics result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!_sessions.TryGetValue(id, out var session))
            throw new KeyNotFoundException($"Quiz session {id} was not found.");

        lock (session)
        {
            session.Result ??= result;
            return Task.FromResult(session.Result);
        }
    }

    private void RemoveExpiredSessions()
    {
        var now = _timeProvider.GetUtcNow();
        foreach (var (id, session) in _sessions)
            if (session.IsExpired(now))
                _sessions.TryRemove(id, out _);
    }
}
