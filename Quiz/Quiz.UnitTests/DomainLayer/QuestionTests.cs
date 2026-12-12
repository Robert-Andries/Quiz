using Quiz.DomainLayer.Entities;
using Xunit;

namespace Quiz.Tests.Domain;

public class QuestionTests
{
    [Fact]
    public void Constructor_AcceptsOneCorrectAnswer()
    {
        var question = new Question(1, "Which option?", null, ["A", "B"], [0], QuestionType.Choice);

        Assert.Equal(0, Assert.Single(question.CorectOption));
    }

    [Fact]
    public void Constructor_RejectsMissingCorrectAnswers()
    {
        Assert.Throws<ArgumentException>(() => new Question(1, "Which option?", null, ["A", "B"], [],
            QuestionType.Choice));
        Assert.Throws<ArgumentException>(() => new Question(1, "Which option?", null, ["A", "B"], null!,
            QuestionType.Choice));
    }
}
