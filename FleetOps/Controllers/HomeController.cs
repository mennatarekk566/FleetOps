using System.Diagnostics;
using FleetOps.Models;
using FleetOps.Security;
using Microsoft.AspNetCore.Mvc;

namespace FleetOps.Controllers;

public class HomeController : Controller
{
    /// <summary>
    /// The public start page. A signed-in user is sent to the dashboard that belongs to their role,
    /// so "/" works for everyone.
    /// </summary>
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated != true)
            return View();

        if (User.IsInRole(FleetRoles.Admin)
            || User.IsInRole(FleetRoles.FleetManager)
            || User.IsInRole(FleetRoles.Dispatcher))
        {
            return RedirectToAction("Index", "Dashboard");
        }

        if (User.IsInRole(FleetRoles.Customer))
            return Redirect("/customer");

        if (User.IsInRole(FleetRoles.Driver))
            return Redirect("/driver");

        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
