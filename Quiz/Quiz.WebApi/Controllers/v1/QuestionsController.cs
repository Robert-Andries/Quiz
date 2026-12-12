using Microsoft.AspNetCore.Mvc;
using Quiz.ApplicationLayer.Services;
using Quiz.DomainLayer.Entities;
using Quiz.DomainLayer.Interfaces;
using Quiz.DomainLayer.Value_Objects;
using Quiz.Shared.Interfaces;

namespace Quiz.WebApi.Controllers.v1;

[ApiController]
[Route("api/v1/[controller]")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class QuestionsController : Controller
{
    /// <summary>
    ///     How long a client has to submit a quiz after getting it.
    /// </summary>
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(2);

    private readonly ILogger<QuestionsController> _logger;
    private readonly QuizService _quizService;
    private readonly IQuestionRepository _repository;
    private readonly IQuizSessionRepository _sessionRepository;
    private readonly IQuizSettings _settings;

    public QuestionsController(ILogger<QuestionsController> logger, IQuestionRepository repository,
        IQuizSessionRepository sessionRepository, IQuizSettings settings)
    {
        _logger = logger;
        _repository = repository;
        _sessionRepository = sessionRepository;
        _settings = settings;
        _quizService = new QuizService(_repository, _settings.MaxNumberOfWrongAnswers);
    }

    /// <summary>
    ///     Starts a quiz: picks random questions, remembers them in a new session and returns them
    ///     without the correct answers. The returned <c>quizId</c> must be sent back with the answers.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<DomainLayer.Entities.Quiz>> GetQuestionsSet()
    {
        var allQuestions = await _repository.GetAllQuestions();
        if (allQuestions is null || !allQuestions.Any())
        {
            _logger.LogWarning("No questions found.");
            return NotFound("No questions available.");
        }

        try
        {
            var questions = _quizService.GetRandomQuestions(allQuestions, _settings.NumberOfQuestions).ToList();
            var session = new QuizSession(Guid.NewGuid(), questions.Select(q => q.Id),
                DateTimeOffset.UtcNow.Add(SessionLifetime));
            await _sessionRepository.AddSession(session);

            var quiz = new DomainLayer.Entities.Quiz(questions) { QuizId = session.Id };
            await _quizService.RemoveQuizCorrectAnswers(quiz);
            return Ok(quiz);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "An error occured while getting questions.");
            return StatusCode(500, "An error occurred while processing your request.");
        }
    }

    /// <summary>
    ///     Finishes a quiz. Only the questions of the session are scored; an unanswered question counts as
    ///     wrong. The first accepted submission is final: submitting again returns the same result.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<Statistics>> PostQuiz([FromBody] QuizSubmission? submission)
    {
        if (submission is null)
        {
            _logger.LogWarning("Received null quiz submission.");
            return BadRequest("Quiz submission cannot be null.");
        }

        try
        {
            var session = await _sessionRepository.GetSession(submission.QuizId);
            if (session is null)
            {
                _logger.LogWarning("Quiz session {QuizId} was not found or has expired.", submission.QuizId);
                return NotFound("Quiz not found or expired.");
            }

            if (session.Result is not null)
                return Ok(session.Result);

            var statistics = await _quizService.CalculateStatistics(session, submission.Answers);
            statistics = await _sessionRepository.SaveResultIfAbsent(session.Id, statistics);
            _logger.LogInformation("Quiz {QuizId} processed successfully. Statistics: {Statistics}",
                session.Id, statistics);
            return Ok(statistics);
        }
        catch (KeyNotFoundException)
        {
            _logger.LogWarning("Quiz session {QuizId} expired while it was being scored.", submission.QuizId);
            return NotFound("Quiz not found or expired.");
        }
        catch (ArgumentException e)
        {
            _logger.LogWarning(e, "Quiz submission rejected: {Message}", e.Message);
            return BadRequest(e.Message);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "An unexpected error occurred: {Message}", e.Message);
            return StatusCode(500, "An unexpected error occurred while processing your request.");
        }
    }
}
