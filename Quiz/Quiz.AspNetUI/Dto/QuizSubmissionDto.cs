namespace Quiz.AspNetUI.Dto;

/// <summary>
/// Class representing a quiz submission.
/// </summary>
public class QuizSubmissionDto
{
    public int QuizId { get; set; }

    /// <summary>
    /// The question the answer is for. A double click or a refresh resends an answer for a question that was
    /// already answered; the controller ignores it.
    /// </summary>
    public int QuestionId { get; set; }
    public List<bool> SelectedAnswer { get; set; } = new();
}