using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using School.Web.Data;
using School.Web.Models;
using School.Web.Services;

namespace School.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController(SchoolDbContext db, SchoolService service) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static readonly string[] Sections = ["classes", "users", "years", "enrollments", "subjects", "lessons", "audit"];

    private async Task<AdminPage> Page(string section, int? yearId, object? form = null)
    {
        var years = await db.AcademicYears.AsNoTracking().OrderByDescending(x => x.Start).ToListAsync();
        yearId ??= years.FirstOrDefault(x => x.IsCurrent)?.Id;
        return new AdminPage {
            Section = section, YearId = yearId, Form = form, Years = years,
            Users = await db.Users.AsNoTracking().OrderBy(x => x.FullName).ToListAsync(),
            Classes = await db.Classes.AsNoTracking().Include(x => x.AcademicYear).Include(x => x.FormTeacher).Where(x => x.AcademicYearId == yearId).OrderBy(x => x.Parallel).ThenBy(x => x.Letter).ToListAsync(),
            Enrollments = await db.Enrollments.AsNoTracking().Include(x => x.Student).Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear).Where(x => x.SchoolClass.AcademicYearId == yearId).OrderByDescending(x => x.Start).ToListAsync(),
            Subjects = await db.Subjects.AsNoTracking().OrderBy(x => x.Name).ToListAsync(),
            Lessons = section == "lessons" ? await db.Lessons.AsNoTracking().Include(x => x.SchoolClass).Include(x => x.Subject).Include(x => x.Teacher).Where(x => x.SchoolClass.AcademicYearId == yearId).OrderBy(x => x.Day).ThenBy(x => x.Number).ToListAsync() : [],
            Audit = section == "audit" ? await db.AuditEntries.AsNoTracking().OrderByDescending(x => x.Id).Take(300).ToListAsync() : []
        };
    }

    [HttpGet]
    public async Task<IActionResult> Index(string section = "classes", int? yearId = null, int? edit = null)
    {
        if (!Sections.Contains(section)) return NotFound();
        object? form = null;
        if (edit.HasValue)
        {
            switch (section)
            {
                case "users":
                    var u = await db.Users.FindAsync(edit.Value); if (u == null) return NotFound();
                    form = new UserForm { Id = u.Id, Login = u.Login, FullName = u.FullName, Role = u.Role, IsActive = u.IsActive, Phone = u.Phone, Email = u.Email, PersonalFileNumber = u.PersonalFileNumber, BirthDate = u.BirthDate }; break;
                case "years":
                    var y = await db.AcademicYears.FindAsync(edit.Value); if (y == null) return NotFound();
                    form = new YearForm { Id = y.Id, Name = y.Name, Start = y.Start, End = y.End, IsCurrent = y.IsCurrent }; break;
                case "classes":
                    var c = await db.Classes.FindAsync(edit.Value); if (c == null) return NotFound(); yearId = c.AcademicYearId;
                    form = new ClassForm { Id = c.Id, AcademicYearId = c.AcademicYearId, Parallel = c.Parallel, Letter = c.Letter, Capacity = c.Capacity, FormTeacherId = c.FormTeacherId }; break;
                case "subjects":
                    var s = await db.Subjects.FindAsync(edit.Value); if (s == null) return NotFound();
                    form = new SubjectForm { Id = s.Id, Name = s.Name, ShortName = s.ShortName, IsActive = s.IsActive }; break;
                case "lessons":
                    var l = await db.Lessons.Include(x => x.SchoolClass).SingleOrDefaultAsync(x => x.Id == edit.Value); if (l == null) return NotFound(); yearId = l.SchoolClass.AcademicYearId;
                    form = new LessonForm { Id = l.Id, SchoolClassId = l.SchoolClassId, SubjectId = l.SubjectId, TeacherId = l.TeacherId, Day = l.Day, Number = l.Number, Room = l.Room }; break;
            }
        }
        return View(await Page(section, yearId, form));
    }

    private async Task<IActionResult> Save(string section, int? yearId, object form, Func<Task> action)
    {
        if (ModelState.IsValid)
        {
            try { await action(); TempData["Success"] = "Изменения сохранены."; return RedirectToAction(nameof(Index), new { section, yearId }); }
            catch (RuleException ex) { ModelState.AddModelError("", ex.Message); }
            catch (DbUpdateException) { ModelState.AddModelError("", "Данные уже изменены или нарушено ограничение базы. Обновите страницу и проверьте значения."); }
        }
        db.ChangeTracker.Clear();
        return View("Index", await Page(section, yearId, form));
    }

    [HttpPost] public Task<IActionResult> SaveUser(UserForm f) => Save("users", null, f, () => service.SaveUser(f, Actor));
    [HttpPost] public Task<IActionResult> SaveYear(YearForm f) => Save("years", null, f, () => service.SaveYear(f, Actor));
    [HttpPost] public Task<IActionResult> SaveClass(ClassForm f) => Save("classes", f.AcademicYearId, f, () => service.SaveClass(f, Actor));
    [HttpPost] public Task<IActionResult> Enroll(EnrollmentForm f) => Save("enrollments", null, f, () => service.Enroll(f, Actor));
    [HttpPost] public Task<IActionResult> SaveSubject(SubjectForm f) => Save("subjects", null, f, () => service.SaveSubject(f, Actor));
    [HttpPost] public Task<IActionResult> SaveLesson(LessonForm f) => Save("lessons", null, f, () => service.SaveLesson(f, Actor));

    private async Task<IActionResult> Operation(string section, Func<Task> action)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Некорректные параметры запроса."; return RedirectToAction(nameof(Index), new { section }); }
        try { await action(); TempData["Success"] = "Операция выполнена."; }
        catch (RuleException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateException) { TempData["Error"] = "Операция отклонена: запись связана с другими данными или уже изменена."; }
        return RedirectToAction(nameof(Index), new { section });
    }
    [HttpPost] public Task<IActionResult> DeleteClass(int id) => Operation("classes", () => service.DeleteClass(id, Actor));
    [HttpPost] public Task<IActionResult> DeleteLesson(int id) => Operation("lessons", () => service.DeleteLesson(id, Actor));
    [HttpPost] public Task<IActionResult> Withdraw(int id, DateOnly end, string reason) => Operation("enrollments", () => service.Withdraw(id, end, reason, Actor));

    [HttpGet]
    public async Task<IActionResult> ClassDetails(int id)
    {
        var c = await db.Classes.AsNoTracking().Include(x => x.AcademicYear).Include(x => x.FormTeacher).SingleOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        ViewBag.Class = c;
        return View(await db.Enrollments.AsNoTracking().Include(x => x.Student).Where(x => x.SchoolClassId == id).OrderBy(x => x.Student.FullName).ToListAsync());
    }
}
