using FluentAssertions;
using Moq;
using Quiz.DomainLayer.Entities;
using Quiz.DomainLayer.Interfaces;
using Quiz.DomainLayer.Value_Objects;
using Xunit;

namespace Quiz.Tests.ApplicationLayer.QuizService;

public class CalculateStatistics
{
    private readonly List<Question> _questions = new()
    {
        new Question { Id = 1, CorectOption = new List<int> { 1 } },
        new Question { Id = 2, CorectOption = new List<int> { 2 } },
        new Question { Id = 3, CorectOption = new List<int> { 3 } },
        new Question { Id = 4, CorectOption = new List<int> { 1 } },
        new Question { Id = 5, CorectOption = new List<int> { 1 } }
    };

    private Quiz.ApplicationLayer.Services.QuizService CreateService(int maxWrongAnswers)
    {
        var mockRepository = new Mock<IQuestionRepository>();
        mockRepository.Setup(repo => repo.GetQuestionById(It.IsAny<int>()))
            .ReturnsAsync((int id) => _questions.FirstOrDefault(q => q.Id == id));
        return new Quiz.ApplicationLayer.Services.QuizService(mockRepository.Object, maxWrongAnswers);
    }

    private QuizSession CreateSession()
    {
        return new QuizSession(Guid.NewGuid(), _questions.Select(q => q.Id), DateTimeOffset.UtcNow.AddHours(1));
    }

    private List<SelectedAnswer> AllCorrectAnswers()
    {
        return _questions.Select(q => new SelectedAnswer(q.Id, q.CorectOption.ToList())).ToList();
    }

    [Fact]
    public async Task ShouldCalculateCorrectly()
    {
        // Arrange
        var quizService = CreateService(3);
        var answers = new List<SelectedAnswer>
        {
            new(1, new List<int> { 1 }),
            new(2, new List<int> { 99 }),
            new(3, new List<int> { 99 }),
            new(4, new List<int> { 1 }),
            new(5, new List<int> { 1 })
        };

        // Act
        var statistics = await quizService.CalculateStatistics(CreateSession(), answers);

        // Assert
        statistics.NumberOfQuestions.Should().Be(_questions.Count);
        statistics.CorrectAnswers.Should().Be(3);
        statistics.WrongAnswers.Should().Be(2);
        statistics.IsPassed.Should().BeTrue();
    }

    [Fact]
    public async Task EmptyAnswers_ShouldCountEveryQuestionAsWrongAndFail()
    {
        // Arrange
        var quizService = CreateService(3);

        // Act
        var statistics = await quizService.CalculateStatistics(CreateSession(), new List<SelectedAnswer>());

        // Assert
        statistics.NumberOfQuestions.Should().Be(_questions.Count);
        statistics.WrongAnswers.Should().Be(_questions.Count);
        statistics.CorrectAnswers.Should().Be(0);
        statistics.IsPassed.Should().BeFalse();
    }

    [Fact]
    public async Task NullAnswers_ShouldCountEveryQuestionAsWrongAndFail()
    {
        // Arrange
        var quizService = CreateService(3);

        // Act
        var statistics = await quizService.CalculateStatistics(CreateSession(), null);

        // Assert
        statistics.WrongAnswers.Should().Be(_questions.Count);
        statistics.IsPassed.Should().BeFalse();
    }

    [Fact]
    public async Task UnansweredQuestion_ShouldCountAsWrong()
    {
        // Arrange
        var quizService = CreateService(0);
        var answers = AllCorrectAnswers();
        answers.RemoveAll(a => a.QuestionId == 3);

        // Act
        var statistics = await quizService.CalculateStatistics(CreateSession(), answers);

        // Assert
        statistics.CorrectAnswers.Should().Be(4);
        statistics.WrongAnswers.Should().Be(1);
        statistics.IsPassed.Should().BeFalse();
    }

    [Fact]
    public async Task AllCorrectAnswers_ShouldPass()
    {
        // Arrange
        var quizService = CreateService(0);

        // Act
        var statistics = await quizService.CalculateStatistics(CreateSession(), AllCorrectAnswers());

        // Assert
        statistics.CorrectAnswers.Should().Be(_questions.Count);
        statistics.WrongAnswers.Should().Be(0);
        statistics.IsPassed.Should().BeTrue();
    }

    [Fact]
    public async Task AnswerForQuestionNotInSession_ShouldThrowArgumentException()
    {
        // Arrange
        var quizService = CreateService(3);
        var session = new QuizSession(Guid.NewGuid(), new[] { 1, 2 }, DateTimeOffset.UtcNow.AddHours(1));
        var answers = new List<SelectedAnswer>
        {
            new(1, new List<int> { 1 }),
            new(2, new List<int> { 2 }),
            new(3, new List<int> { 3 }) // exists in the repository, but was not given out in this quiz
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => quizService.CalculateStatistics(session, answers));
    }

    [Fact]
    public async Task SameQuestionAnsweredTwice_ShouldThrowArgumentException()
    {
        // Arrange
        var quizService = CreateService(3);
        var answers = AllCorrectAnswers();
        answers.Add(new SelectedAnswer(1, new List<int> { 99 }));

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            quizService.CalculateStatistics(CreateSession(), answers));
    }

    [Fact]
    public async Task NullSession_ShouldThrowArgumentNullException()
    {
        // Arrange
        var quizService = CreateService(3);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            quizService.CalculateStatistics(null!, AllCorrectAnswers()));
    }
}
