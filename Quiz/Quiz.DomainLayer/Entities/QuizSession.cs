namespace Quiz.DomainLayer.Entities;

/// <summary>
///     A quiz handed out by the server. It remembers which questions were given, so a submission
///     is scored against them and not against whatever the client sends back.
/// </summary>
public class QuizSession
{
    public QuizSession(Guid id, IEnumerable<int> questionIds, DateTimeOffset expiresAt)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Session id cannot be empty.", nameof(id));
        var ids = questionIds?.ToList() ?? throw new ArgumentNullException(nameof(questionIds));
        if (ids.Count == 0)
            throw new ArgumentException("A quiz session must contain questions.", nameof(questionIds));
        if (ids.Distinct().Count() != ids.Count)
            throw new ArgumentException("A quiz session cannot contain the same question twice.",
                nameof(questionIds));

        Id = id;
        QuestionIds = ids.AsReadOnly();
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; }

    /// <summary>
    ///     Ids of the questions given to the client, in the order they were given.
    /// </summary>
    public IReadOnlyList<int> QuestionIds { get; }

    public DateTimeOffset ExpiresAt { get; }

    /// <summary>
    ///     Result of the first accepted submission, or null if the quiz has not been submitted yet.
    /// </summary>
    public Statistics? Result { get; set; }

    public bool IsExpired(DateTimeOffset now)
    {
        return now >= ExpiresAt;
    }
}
