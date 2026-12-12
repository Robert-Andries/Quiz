using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Quiz.DomainLayer.Entities;
using Quiz.DomainLayer.Value_Objects;
using Quiz.PersistenceLayer;
using Quiz.PersistenceLayer.DbContexts;
using Xunit;

namespace Quiz.Tests.PersistenceLayer;

public class QuizRepositoryTests
{
    [Fact]
    public async Task SaveQuiz_ShouldKeepRepeatedQuestionsIndependentAcrossWebRequests()
    {
        var options = new DbContextOptionsBuilder<QuizDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var first = new DomainLayer.Entities.Quiz([new Question { Id = 42, Text = "Original" }]);
        var second = new DomainLayer.Entities.Quiz([new Question { Id = 42, Text = "Updated" }]);

        await using (var context = new QuizDbContext(options))
            await new QuizRepository(context).SaveQuiz(first);
        await using (var context = new QuizDbContext(options))
            await new QuizRepository(context).SaveQuiz(second);

        await using (var context = new QuizDbContext(options))
        {
            var repository = new QuizRepository(context);
            var quiz = await repository.GetQuizById(second.Id);
            quiz.Answer.Add(new SelectedAnswer(quiz.CurrentQuestion!.Id, [0]));
            quiz.NextQuestion();
            await repository.SaveQuiz(quiz);
        }

        await using var verify = new QuizDbContext(options);
        var reader = new QuizRepository(verify);
        var original = await reader.GetQuizById(first.Id);
        var completed = await reader.GetQuizById(second.Id);
        original.Questions.Should().ContainSingle(q => q.Id == 42 && q.Text == "Original");
        original.Answer.Should().BeEmpty();
        original.IsComplete.Should().BeFalse();
        completed.Questions.Should().ContainSingle(q => q.Id == 42 && q.Text == "Updated");
        completed.Answer.Should().ContainSingle(a => a.QuestionId == 42);
        completed.IsComplete.Should().BeTrue();
    }
}
