using System.Net.Http;
using Quiz.DomainLayer.Entities;
using Quiz.DomainLayer.Value_Objects;
using Quiz.WPFUI.Dto;
using Quiz.WPFUI.Interfaces;
using Quiz.WPFUI.Models;
using Quiz.WPFUI.Utilities;

namespace Quiz.WPFUI.ViewModels;

public class QuizViewModel : BaseViewModel
{
    #region Private Fields
    private string _questionNumber = String.Empty;
    private List<QuestionSubmissionDto> _questionsDtos = new();
    private string _questionText = String.Empty;
    private SubmissionResult? _result;
    #endregion
    
    public QuizViewModel(INavigationStore navigationStore, DomainLayer.Entities.Quiz quiz, Statistics statistics,
        IHttpClientFactory factory) : base(navigationStore)
    {
        Quiz = quiz;
        NextQuestionCommand = new AsyncDelegateCommand(NextQuestionExecute, () => IsAnswering);
        RetryCommand = new AsyncDelegateCommand(SubmitAnswers, () => CanRetry);
        BackToStartCommand = new DelegateCommand(() => NavigationStore.NavigateTo<HomeViewModel>());
        Statistics = statistics;
        ReloadDto();
        UpdateQuestionInfo();
        Client = factory.CreateClient("questions");
        if(Client.BaseAddress == null)
            throw new Exception("Client.BaseAddress is null");
    }

    #region Properties

    private HttpClient Client { get; set; }
    public Statistics Statistics { get; set; }

    public DomainLayer.Entities.Quiz Quiz { get; set; }

    public bool IsAnswering => !Quiz.IsComplete;
    public bool CanRetry => _result == SubmissionResult.Unavailable;
    public bool ShowRecoveryOptions => _result is SubmissionResult.SessionExpired or SubmissionResult.Rejected
        or SubmissionResult.Unavailable;

    public List<QuestionSubmissionDto> QuestionsDtos
    {
        get => _questionsDtos;
        set
        {
            if (Equals(value, _questionsDtos)) return;
            _questionsDtos = value;
            OnPropertyChanged();
        }
    }

    public string QuestionNumber
    {
        get => _questionNumber;
        set
        {
            if (value == _questionNumber) return;
            _questionNumber = value;
            OnPropertyChanged();
        }
    }

    public string QuestionText
    {
        get => _questionText;
        set
        {
            if (value == _questionText) return;
            _questionText = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Commands

    public AsyncDelegateCommand NextQuestionCommand { get; }
    public AsyncDelegateCommand RetryCommand { get; }
    public DelegateCommand BackToStartCommand { get; }

    #endregion

    #region Execute

    private async Task NextQuestionExecute()
    {
        int questionId = Quiz.CurrentQuestion!.Id;
        var selectedOptions = QuestionsDtos
            .Where(dto => dto.IsChecked)
            .Select(dto => Quiz.CurrentQuestion.Options.IndexOf(dto.OptionText))
            .Where(index => index != -1)
            .ToList();

        Quiz.Answer.Add(new SelectedAnswer
        {
            QuestionId = questionId,
            SelectedAnswers = selectedOptions
        });

        Quiz.NextQuestion();
        if (Quiz.IsComplete)
        {
            OnPropertyChanged(nameof(IsAnswering));
            QuestionsDtos = [];
            QuestionNumber = "Quiz results";
            await SubmitAnswers();
            return;
        }
        
        OnPropertyChanged(nameof(Quiz.CurrentQuestion.Text));
        ReloadDto();
        UpdateQuestionInfo();
    }
    #endregion

    #region Methods
    private async Task SubmitAnswers()
    {
        SetResult(null);
        QuestionText = "Sit tight, calculating results...";
        var result = await Statistics.GetStatistics(Client, Quiz);
        if (result == SubmissionResult.Success)
        {
            NavigationStore.NavigateTo<FinishViewModel>();
            return;
        }

        QuestionText = result switch
        {
            SubmissionResult.SessionExpired => "Your quiz session expired or could not be found. Please start a new quiz.",
            SubmissionResult.Rejected => "The server rejected your answers. Please start a new quiz.",
            _ => "We couldn't get your results. You can retry without losing your answers."
        };
        SetResult(result);
    }

    private void SetResult(SubmissionResult? result)
    {
        _result = result;
        OnPropertyChanged(nameof(ShowRecoveryOptions));
        OnPropertyChanged(nameof(CanRetry));
        RetryCommand.RaiseCanExecuteChanged();
    }

    private void ReloadDto()
    {
        QuestionsDtos = Quiz.CurrentQuestion!.Options
            .Distinct()
            .Select(opt => new QuestionSubmissionDto
            {
                IsChecked = false,
                OptionText = opt
            })
            .ToList();
    }
    private void UpdateQuestionInfo()
    {
        QuestionNumber = $"Question {Quiz.CurentQuestionIndex + 1} of {Quiz.Questions.Count}";
        QuestionText = Quiz.CurrentQuestion!.Text;
    }
    #endregion
}
