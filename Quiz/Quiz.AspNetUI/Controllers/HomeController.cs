using Microsoft.AspNetCore.Mvc;
using Quiz.AspNetUI.ViewModels;

namespace Quiz.AspNetUI.Controllers;

public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet]
    public IActionResult GoToQuiz()
    {
        return RedirectToAction("Index", "Quiz");
    }

    [HttpGet]
    public IActionResult Error(string message)
    {
        var errorViewModel = new ErrorViewModel
        {
            ErrorMessage = message
        };
        return View(errorViewModel);
    }
}
