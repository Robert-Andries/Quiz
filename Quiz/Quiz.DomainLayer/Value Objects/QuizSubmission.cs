namespace Quiz.DomainLayer.Value_Objects;

/// <summary>
///     What a client sends to finish a quiz: the id it got from the server and its answers.
/// </summary>
public class QuizSubmission
{
    public QuizSubmission()
    {
        Answers = new List<SelectedAnswer>();
    }

    public QuizSubmission(Guid quizId, List<SelectedAnswer> answers)
    {
        QuizId = quizId;
        Answers = answers;
    }

    public Guid QuizId { get; set; }
    public List<SelectedAnswer> Answers { get; set; }
}
