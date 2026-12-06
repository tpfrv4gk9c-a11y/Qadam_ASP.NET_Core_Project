using Microsoft.AspNetCore.Mvc;

namespace Qadam.Controllers;

public class HomeController : Controller
{
    public IActionResult Index() => View();
    public IActionResult Courses() => View();
    public IActionResult Games() => View();
    public IActionResult Assistant() => View();
    public IActionResult Login() => View();
    public IActionResult Register() => View();
}
