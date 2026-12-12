using Microsoft.Extensions.DependencyInjection;
using Quiz.WPFUI.Interfaces;
using Quiz.WPFUI.Stores;
using Quiz.WPFUI.ViewModels;

namespace Quiz.WPFUI.Startup;

public static class AddViewModels
{
    /// <summary>
    /// Adds the necessary view models and navigation store for quiz functionality to the service collection.
    /// </summary>
    public static IServiceCollection AddQuizViewModels(this IServiceCollection service)
    {
        service.AddScoped<INavigationStore, NavigationStore>();
        service.AddScoped<MainViewModel>();
        service.AddTransient<HomeViewModel>();
        service.AddTransient<QuizViewModel>();
        service.AddScoped<FinishViewModel>();
        
        return service;
    }
}
