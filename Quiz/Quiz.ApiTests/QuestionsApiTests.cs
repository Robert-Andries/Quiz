using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Quiz.DomainLayer.Entities;
using Quiz.DomainLayer.Value_Objects;
using Quiz.PersistenceLayer.DbContexts;
using Xunit;

namespace Quiz.ApiTests;

public class QuestionsApiTests : IClassFixture<CustomWebApplicationFactory<Program>>
{
    private const string Endpoint = "/api/v1/Questions";
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory<Program> _factory;

    public QuestionsApiTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<DomainLayer.Entities.Quiz> StartQuiz()
    {
        var response = await _client.GetAsync(Endpoint);
        response.EnsureSuccessStatusCode();
        var quiz = await response.Content.ReadFromJsonAsync<DomainLayer.Entities.Quiz>();
        quiz.Should().NotBeNull();
        return quiz!;
    }

    private List<SelectedAnswer> CorrectAnswersFor(DomainLayer.Entities.Quiz quiz)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestionsDbContext>();
        return quiz.Questions
            .Select(q => new SelectedAnswer(q.Id, db.Questions.Single(x => x.Id == q.Id).CorectOption.ToList()))
            .ToList();
    }

    [Fact]
    public async Task GetQuestionsSet_DoesNotCacheOrReuseQuizSessions()
    {
        using var first = await _client.GetAsync(Endpoint);
        first.EnsureSuccessStatusCode();
        Assert.True(first.Headers.CacheControl?.NoStore);
        var quiz = await first.Content.ReadFromJsonAsync<DomainLayer.Entities.Quiz>();

        var next = await StartQuiz();
        next.QuizId.Should().NotBe(quiz!.QuizId);
    }

    [Fact]
    public async Task GetQuestionsSet_ReturnsQuizWithIdAndNoCorrectAnswers()
    {
        var quiz = await StartQuiz();

        quiz.QuizId.Should().NotBeEmpty();
        quiz.Questions.Should().NotBeEmpty();
        quiz.Questions.Should().OnlyContain(q => q.CorectOption.Count == 0);
    }

    [Fact]
    public async Task PostQuiz_Passes_WhenAllAnswersAreCorrect()
    {
        var quiz = await StartQuiz();

        var response = await _client.PostAsJsonAsync(Endpoint,
            new QuizSubmission(quiz.QuizId, CorrectAnswersFor(quiz)));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var statistics = await response.Content.ReadFromJsonAsync<Statistics>();
        statistics!.IsPassed.Should().BeTrue();
        statistics.NumberOfQuestions.Should().Be(quiz.Questions.Count);
        statistics.WrongAnswers.Should().Be(0);
    }

    [Fact]
    public async Task PostQuiz_Fails_WhenAnswersAreEmpty()
    {
        var quiz = await StartQuiz();

        var response = await _client.PostAsJsonAsync(Endpoint,
            new QuizSubmission(quiz.QuizId, new List<SelectedAnswer>()));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var statistics = await response.Content.ReadFromJsonAsync<Statistics>();
        statistics!.IsPassed.Should().BeFalse();
        statistics.NumberOfQuestions.Should().Be(quiz.Questions.Count);
        statistics.WrongAnswers.Should().Be(quiz.Questions.Count);
    }

    [Fact]
    public async Task PostQuiz_ReturnsBadRequest_WhenAnswerIsForQuestionNotInQuiz()
    {
        var quiz = await StartQuiz();
        int foreignQuestionId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuestionsDbContext>();
            var quizQuestionIds = quiz.Questions.Select(q => q.Id).ToList();
            foreignQuestionId = db.Questions.Select(q => q.Id).ToList().First(id => !quizQuestionIds.Contains(id));
        }

        var answers = CorrectAnswersFor(quiz);
        answers.Add(new SelectedAnswer(foreignQuestionId, new List<int> { 0, 1 }));
        var response = await _client.PostAsJsonAsync(Endpoint, new QuizSubmission(quiz.QuizId, answers));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostQuiz_ReturnsNotFound_WhenQuizIdIsUnknown()
    {
        var response = await _client.PostAsJsonAsync(Endpoint,
            new QuizSubmission(Guid.NewGuid(), new List<SelectedAnswer>()));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PostQuiz_ReturnsFirstResult_WhenSubmittedAgain()
    {
        var quiz = await StartQuiz();
        await _client.PostAsJsonAsync(Endpoint, new QuizSubmission(quiz.QuizId, new List<SelectedAnswer>()));

        var response = await _client.PostAsJsonAsync(Endpoint,
            new QuizSubmission(quiz.QuizId, CorrectAnswersFor(quiz)));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var statistics = await response.Content.ReadFromJsonAsync<Statistics>();
        statistics!.IsPassed.Should().BeFalse();
    }

    [Fact]
    public async Task PostQuiz_ReturnsBadRequest_WhenSubmissionIsNull()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, (QuizSubmission?)null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
