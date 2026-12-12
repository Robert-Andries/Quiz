using FluentAssertions;
using Quiz.DomainLayer.Entities;
using Quiz.PersistenceLayer;
using Xunit;

namespace Quiz.Tests.PersistenceLayer;

public class InMemoryQuizSessionRepositoryTests
{
    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    [Fact]
    public async Task GetSession_ShouldReturnAddedSession()
    {
        var repository = new InMemoryQuizSessionRepository();
        var session = new QuizSession(Guid.NewGuid(), new[] { 1, 2 }, DateTimeOffset.UtcNow.AddHours(1));

        await repository.AddSession(session);

        (await repository.GetSession(session.Id)).Should().BeSameAs(session);
    }

    [Fact]
    public async Task GetSession_ShouldReturnNullForUnknownId()
    {
        var repository = new InMemoryQuizSessionRepository();

        (await repository.GetSession(Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task GetSession_ShouldReturnNullOnceExpired()
    {
        var clock = new ManualTimeProvider();
        var repository = new InMemoryQuizSessionRepository(clock);
        var session = new QuizSession(Guid.NewGuid(), new[] { 1 }, clock.Now.AddMinutes(10));
        await repository.AddSession(session);

        clock.Now = clock.Now.AddMinutes(10);

        (await repository.GetSession(session.Id)).Should().BeNull();
    }

    [Fact]
    public async Task SaveResultIfAbsent_ShouldKeepTheFirstResult()
    {
        var repository = new InMemoryQuizSessionRepository();
        var session = new QuizSession(Guid.NewGuid(), new[] { 1, 2 }, DateTimeOffset.UtcNow.AddHours(1));
        await repository.AddSession(session);
        var first = new Statistics(2, 2, 0);
        var second = new Statistics(2, 0, 0);

        (await repository.SaveResultIfAbsent(session.Id, first)).Should().BeSameAs(first);
        (await repository.SaveResultIfAbsent(session.Id, second)).Should().BeSameAs(first);
        session.Result.Should().BeSameAs(first);
    }

    [Fact]
    public void QuizSession_ShouldRejectDuplicateQuestions()
    {
        var act = () => new QuizSession(Guid.NewGuid(), new[] { 1, 1 }, DateTimeOffset.UtcNow.AddHours(1));

        act.Should().Throw<ArgumentException>();
    }
}
