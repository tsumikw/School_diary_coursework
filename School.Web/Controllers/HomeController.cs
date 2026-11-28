using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using School.Web.Data;
using School.Web.Models;

namespace School.Web.Controllers;

[Authorize]
public class HomeController(SchoolDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Year = await db.AcademicYears.AsNoTracking().SingleOrDefaultAsync(x => x.IsCurrent);
        ViewBag.ClassCount = await db.Classes.CountAsync(x => x.AcademicYear.IsCurrent);
        ViewBag.StudentCount = await db.Users.CountAsync(x => x.Role == Roles.Student && x.IsActive);
        ViewBag.TeacherCount = await db.Users.CountAsync(x => x.Role == Roles.Teacher && x.IsActive);
        return View();
    }

    [AllowAnonymous]
    public IActionResult Error() { Response.StatusCode = 500; return View(); }
}
