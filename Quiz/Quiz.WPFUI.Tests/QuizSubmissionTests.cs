using System.Net;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Quiz.DomainLayer.Entities;
using Quiz.WPFUI.Interfaces;
using Quiz.WPFUI.Models;
using Quiz.WPFUI.Startup;
using Quiz.WPFUI.ViewModels;
using Xunit;

namespace Quiz.WPFUI.Tests;

public class QuizSubmissionTests
{
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "expired")]
    [InlineData(HttpStatusCode.BadRequest, "rejected")]
    public async Task PermanentFailure_StopsAfterOnePostAndAllowsStartingAFreshQuiz(
        HttpStatusCode status, string message)
    {
        using var api = new QuizApi(status);
        using var services = CreateServices(api);
        var navigation = services.GetRequiredService<INavigationStore>();
        navigation.NavigateTo<QuizViewModel>();
        var first = Assert.IsType<QuizViewModel>(navigation.CurrentViewModel);

        await first.NextQuestionCommand.Execute().WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Single(api.Submissions);
        Assert.Contains(message, first.QuestionText);
        Assert.True(first.ShowRecoveryOptions);
        Assert.False(first.RetryCommand.CanExecute());
        Assert.False(first.NextQuestionCommand.CanExecute());

        first.BackToStartCommand.Execute();
        var home = Assert.IsType<HomeViewModel>(navigation.CurrentViewModel);
        await home.StartCommand.Execute();

        var next = Assert.IsType<QuizViewModel>(navigation.CurrentViewModel);
        Assert.Equal(api.NewQuizId, next.Quiz.QuizId);
        Assert.Equal("New question", next.QuestionText);
        Assert.Single(next.Quiz.Questions);
        Assert.Empty(next.Quiz.Answer);
        Assert.True(next.NextQuestionCommand.CanExecute());
    }

    [Fact]
    public async Task TemporaryFailure_ManualRetrySendsTheSameAnswersAndShowsResults()
    {
        using var api = new QuizApi(HttpStatusCode.ServiceUnavailable);
        using var services = CreateServices(api);
        var quiz = services.GetRequiredService<QuizViewModel>();
        quiz.QuestionsDtos[0].IsChecked = true;

        await quiz.NextQuestionCommand.Execute().WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Single(api.Submissions);
        Assert.True(quiz.RetryCommand.CanExecute());
        await quiz.RetryCommand.Execute();

        Assert.Equal(2, api.Submissions.Count);
        Assert.Equal(api.Submissions[0], api.Submissions[1]);
        Assert.Single(quiz.Quiz.Answer);
        var finish = Assert.IsType<FinishViewModel>(quiz.NavigationStore.CurrentViewModel);
        Assert.Equal(1, finish.Statistics.CorrectAnswers);
    }

    private static ServiceProvider CreateServices(QuizApi api)
    {
        var services = new ServiceCollection();
        services.AddQuizDependencyInjection();
        services.AddQuizViewModels();
        services.AddScoped<Func<Type, BaseViewModel>>(sp => type => (BaseViewModel)sp.GetRequiredService(type));
        services.AddSingleton<IHttpClientFactory>(api);
        var provider = services.BuildServiceProvider();
        var quiz = provider.GetRequiredService<DomainLayer.Entities.Quiz>();
        quiz.QuizId = Guid.NewGuid();
        quiz.Questions.Add(new Question { Id = 1, Text = "First question", Options = ["A", "B"] });
        return provider;
    }

    private sealed class QuizApi(HttpStatusCode firstStatus) : HttpMessageHandler, IHttpClientFactory
    {
        public Guid NewQuizId { get; } = Guid.NewGuid();
        public List<string> Submissions { get; } = [];

        public HttpClient CreateClient(string name) =>
            new(this, disposeHandler: false) { BaseAddress = new Uri("https://quiz.test/") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        $$"""{"quizId":"{{NewQuizId}}","questions":[{"id":2,"text":"New question"}]}""")
                };

            Submissions.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            if (Submissions.Count == 1)
                return new HttpResponseMessage(firstStatus);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"numberOfQuestions":1,"correctAnswers":1,"isPassed":true}""")
            };
        }
    }
}
