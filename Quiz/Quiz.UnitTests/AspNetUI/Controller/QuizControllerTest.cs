using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quiz.AspNetUI.Controllers;
using Quiz.AspNetUI.Dto;
using Quiz.AspNetUI.Services;
using Quiz.DomainLayer.Entities;
using Quiz.DomainLayer.Interfaces;
using Xunit;

namespace Quiz.Tests.AspNetUI.Controller;

public class QuizControllerTest
{
    private readonly DomainLayer.Entities.Quiz _quiz = new(new List<Question>
    {
        new() { Id = 1, Options = new List<string> { "A", "B" } },
        new() { Id = 2, Options = new List<string> { "C", "D" } }
    });

    private readonly Mock<IQuizRepository> _mockRepository = new();

    private QuizController CreateController()
    {
        _mockRepository.Setup(repo => repo.GetQuizById(It.IsAny<int>())).ReturnsAsync(_quiz);
        var mockClientFactory = new Mock<IHttpClientFactory>();
        mockClientFactory.Setup(factory => factory.CreateClient(It.IsAny<string>())).Returns(new HttpClient());
        return new QuizController(NullLogger<QuizController>.Instance, mockClientFactory.Object,
            new QuizUiService(_mockRepository.Object));
    }

    [Fact]
    public async Task ShouldSaveAnswerForCurrentQuestion()
    {
        // Arrange
        var controller = CreateController();
        var submission = new QuizSubmissionDto { QuestionId = 1, SelectedAnswer = new List<bool> { true, false } };

        // Act
        await controller.Index(submission);

        // Assert
        _quiz.Answer.Should().ContainSingle(a => a.QuestionId == 1);
        _quiz.CurrentQuestion!.Id.Should().Be(2);
    }

    [Fact]
    public async Task ShouldIgnoreAnswerForQuestionThatIsNotCurrent()
    {
        // Arrange
        var controller = CreateController();
        _quiz.NextQuestion(); // question 1 was already answered, e.g. by the first click of a double click
        var submission = new QuizSubmissionDto { QuestionId = 1, SelectedAnswer = new List<bool> { true, false } };

        // Act
        var result = await controller.Index(submission);

        // Assert
        result.Should().BeOfType<ViewResult>();
        _quiz.Answer.Should().BeEmpty();
        _quiz.CurrentQuestion!.Id.Should().Be(2);
        _mockRepository.Verify(repo => repo.SaveQuiz(It.IsAny<DomainLayer.Entities.Quiz>()), Times.Never);
    }

    [Fact]
    public async Task ShouldRedirectToFinishWhenQuizIsComplete()
    {
        // Arrange
        var controller = CreateController();
        _quiz.NextQuestion();
        _quiz.NextQuestion();
        var submission = new QuizSubmissionDto { QuestionId = 2, SelectedAnswer = new List<bool> { true, false } };

        // Act
        var result = await controller.Index(submission);

        // Assert
        result.Should().BeOfType<RedirectToActionResult>().Which.ControllerName.Should().Be("Finish");
        _quiz.Answer.Should().BeEmpty();
    }
}
