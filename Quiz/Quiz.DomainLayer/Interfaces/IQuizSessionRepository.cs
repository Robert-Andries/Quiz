using Quiz.DomainLayer.Entities;

namespace Quiz.DomainLayer.Interfaces;

public interface IQuizSessionRepository
{
    Task AddSession(QuizSession session);

    /// <summary>
    ///     Returns the session, or null if it does not exist or has expired.
    /// </summary>
    Task<QuizSession?> GetSession(Guid id);

    /// <summary>
    ///     Stores <paramref name="result" /> as the session's result unless one is already stored,
    ///     and returns the stored result. Concurrent callers all get the same, first stored result.
    /// </summary>
    Task<Statistics> SaveResultIfAbsent(Guid id, Statistics result);
}
