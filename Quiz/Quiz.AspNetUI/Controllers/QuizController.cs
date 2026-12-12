using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Quiz.AspNetUI.Dto;
using Quiz.AspNetUI.Services;
using Quiz.AspNetUI.ViewModels;
using Quiz.DomainLayer.Value_Objects;

namespace Quiz.AspNetUI.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class QuizController : Controller
{
    private readonly IHttpClientFactory _clientFactory;
    private readonly ILogger<QuizController> _logger;
    private readonly QuizUiService _quizUiService;

    public QuizController(ILogger<QuizController> logger, IHttpClientFactory clientFactory, QuizUiService quizUiService)
    {
        _logger = logger;
        _quizUiService = quizUiService;
        _clientFactory = clientFactory;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
    {
        try
        {
            using var healthClient = _clientFactory.CreateClient("apiHealth");
            using var health = await healthClient.GetAsync("", cancellationToken);
            health.EnsureSuccessStatusCode();

            using var client = _clientFactory.CreateClient("api");
            using var response = await client.GetAsync("", cancellationToken);
            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            if (string.IsNullOrEmpty(responseBody))
            {
                _logger.LogWarning("Received empty response from the API.");
                return RedirectToAction("Error", "Home",
                    new { message = "An internal error has occured! Please try again later." });
            }

            DomainLayer.Entities.Quiz quiz;
            try
            {
                quiz = JsonConvert.DeserializeObject<DomainLayer.Entities.Quiz>(responseBody)
                       ?? throw new JsonSerializationException("Deserialized object is null.");
            }
            catch (JsonSerializationException ex)
            {
                _logger.LogError(ex, "Failed to deserialize quiz data. Response: {ResponseBody}", responseBody);
                return RedirectToAction("Error", "Home",
                    new { message = "An internal error has occured! Please try again later." });
            }

            if (quiz.Questions.Count == 0)
            {
                _logger.LogWarning("Quiz received contains no questions.");
                return RedirectToAction("Error", "Home",
                    new { message = "An internal error has occured! Please try again later." });
            }

            quiz.CurrentQuestion!.Options = quiz.CurrentQuestion.Options.Distinct().ToList();

            await _quizUiService.SaveQuiz(quiz);
            QuizViewModel viewModel = new QuizViewModel(quiz);
            return View(viewModel);
        }
        catch (Exception e) when (e is HttpRequestException or UriFormatException ||
                                  e is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(e, "The quiz API was unavailable when starting a quiz.");
            return RedirectToAction("Error", "Home",
                new { message = "The quiz service is unavailable. Please try again later." });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Index(QuizSubmissionDto vm)
    {
        if (ModelState.IsValid == false)
        {
            _logger.LogWarning("Invalid model state received in POST request.");
            return RedirectToAction("Error", "Home",
                new { message = "An internal error has occured! Please try again later." });
        }

        DomainLayer.Entities.Quiz quiz;
        try
        {
            quiz = await _quizUiService.GetQuizById(vm.QuizId);
        }
        catch (NullReferenceException e)
        {
            _logger.LogWarning(e, "Invalid quiz ID: {QuizId}", vm.QuizId);
            return RedirectToAction("Error", "Home",
                new { message = "An internal error has occured! Please try again later." });
        }

        if (quiz.IsComplete)
            return RedirectToAction("Index", "Finish", new { quizId = quiz.Id });

        if (vm.QuestionId != quiz.CurrentQuestion!.Id)
        {
            _logger.LogInformation("Ignored answer for question {QuestionId}: it is not the current question.",
                vm.QuestionId);
            ModelState.Clear();
            return View(new QuizViewModel(quiz));
        }

        quiz.Answer.Add(new SelectedAnswer
        {
            QuestionId = quiz.CurrentQuestion!.Id,
            SelectedAnswers = vm.SelectedAnswer
                .Select((value, index) => new { value, index })
                .Where(x => x.value)
                .Select(x => x.index)
                .ToList()
        });
        quiz.NextQuestion();
        await _quizUiService.SaveQuiz(quiz);

        if (quiz.IsComplete)
            return RedirectToAction("Index", "Finish", new { quizId = quiz.Id });

        ModelState.Clear();
        QuizViewModel viewModel = new QuizViewModel(quiz);
        return View(viewModel);
    }
}
