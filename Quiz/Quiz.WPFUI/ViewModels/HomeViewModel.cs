using System.Net.Http;
using Newtonsoft.Json;
using Quiz.WPFUI.Interfaces;
using Quiz.WPFUI.Models;
using Quiz.WPFUI.Utilities;

namespace Quiz.WPFUI.ViewModels;

public class HomeViewModel : BaseViewModel
{
    private string _welcomeMessage = String.Empty;
    private readonly HttpClient _baseClient;
    private readonly HttpClient _quizClient;
    private readonly DomainLayer.Entities.Quiz _quiz;

    public HomeViewModel(INavigationStore navigationStore, IHttpClientFactory factory, DomainLayer.Entities.Quiz quiz) : base(navigationStore)
    {
        _quiz = quiz;
        _baseClient = factory.CreateClient("apiBaseAdress");
        _quizClient = factory.CreateClient("questions");
        WelcomeMessage = "Press the below button when you are ready. Make sure you have stabile internet, and good luck!";
        StartCommand = new AsyncDelegateCommand(StartExecute);
    }

    #region Proprieties
    public string WelcomeMessage
    {
        get => _welcomeMessage;
        set
        {
            _welcomeMessage = value;
            OnPropertyChanged();
        }
    }
    #endregion
    
    #region Commands
    public AsyncDelegateCommand StartCommand { get; }
    #endregion
    
    #region Execute
    private async Task StartExecute()
    {
        WelcomeMessage = "We are trying to connect you to the quiz. Please wait...";
        if (await ApiUtilities.IsApiIsRunning(_baseClient) == false)
        {
            WelcomeMessage = "The API is currently unavailable. Please try again later.";
            return;
        }
        try
        {
            using var response = await _quizClient.GetAsync("");
            response.EnsureSuccessStatusCode();
            
            var content = await response.Content.ReadAsStringAsync();
            
            var nextQuiz = JsonConvert.DeserializeObject<DomainLayer.Entities.Quiz>(content);
            if (nextQuiz?.Questions is not { Count: > 0 })
            {
                WelcomeMessage = "The API is currently unavailable. Please try again later.";
                return;
            }

            // Replace the previous attempt in the shared quiz, including its answers.
            _quiz.QuizId = nextQuiz.QuizId;
            _quiz.Questions = nextQuiz.Questions;
            _quiz.Answer.Clear();
            _quiz.CurentQuestionIndex = 0;
            _quiz.IsComplete = false;
        }
        catch (Exception)
        {
            WelcomeMessage = "The API is currently unavailable. Please try again later.";
            return;
        }
        NavigationStore.NavigateTo<QuizViewModel>();
    }
    #endregion
}
