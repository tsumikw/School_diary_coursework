using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using School.Web.Data;
using School.Web.Models;
using School.Web.Services;

namespace School.Web.Controllers;

[Authorize]
public class StudyController(SchoolDbContext db, SchoolService service) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static (DateOnly, DateOnly) Period(DateOnly? from, DateOnly? to)
    {
        var now = SchoolService.Today;
        return (from ?? new DateOnly(now.Year, now.Month, 1), to ?? now);
    }
    private async Task<JournalPage> JournalModel(int? classId, int? subjectId, DateOnly? from, DateOnly? to, GradeForm? form = null)
    {
        var assignments = await db.Lessons.AsNoTracking().Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear).Include(x => x.Subject).Where(x => x.TeacherId == Actor).ToListAsync();
        var first = assignments.FirstOrDefault(x => x.SchoolClass.AcademicYear.IsCurrent) ?? assignments.FirstOrDefault();
        var c = classId ?? first?.SchoolClassId ?? 0;
        var s = subjectId ?? first?.SubjectId ?? 0;
        var (start, end) = Period(from, to);
        if (end < start) { ModelState.AddModelError("", "Конец периода раньше начала."); end = start; }
        var allowed = assignments.Any(x => x.SchoolClassId == c && x.SubjectId == s);
        if (!allowed && c != 0) throw new RuleException("Нет доступа к выбранному журналу.");
        var enrollments = allowed ? await db.Enrollments.AsNoTracking().Include(x => x.Student).Where(x => x.SchoolClassId == c && x.Start <= end && (x.End == null || x.End > start)).OrderBy(x => x.Student.FullName).ToListAsync() : [];
        return new JournalPage {
            Assignments = assignments, ClassId = c, SubjectId = s, From = start, To = end,
            Students = enrollments.DistinctBy(x => x.StudentId).ToList(),
            Grades = allowed ? await db.Grades.AsNoTracking().Include(x => x.Student).Include(x => x.Teacher).Where(x => x.SchoolClassId == c && x.SubjectId == s && x.Date >= start && x.Date <= end).OrderByDescending(x => x.Date).ToListAsync() : [],
            Form = form ?? new GradeForm { SchoolClassId = c, SubjectId = s }
        };
    }

    [HttpGet, Authorize(Roles = Roles.Teacher)]
    public async Task<IActionResult> Journal(int? classId, int? subjectId, DateOnly? from, DateOnly? to, int? edit)
    {
        GradeForm? form = null;
        if (edit.HasValue)
        {
            var g = await db.Grades.AsNoTracking().SingleOrDefaultAsync(x => x.Id == edit && x.TeacherId == Actor);
            if (g == null) return NotFound();
            classId = g.SchoolClassId; subjectId = g.SubjectId;
            form = new GradeForm { Id = g.Id, SchoolClassId = g.SchoolClassId, SubjectId = g.SubjectId, StudentId = g.StudentId, Date = g.Date, Value = g.Value, WorkType = g.WorkType, Comment = g.Comment, Version = g.Version };
        }
        try { return View(await JournalModel(classId, subjectId, from, to, form)); }
        catch (RuleException) { return Forbid(); }
    }

    [HttpPost, Authorize(Roles = Roles.Teacher)]
    public async Task<IActionResult> SaveGrade(GradeForm f)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await service.SaveGrade(f, Actor); TempData["Success"] = "Оценка сохранена.";
                return RedirectToAction(nameof(Journal), new { classId = f.SchoolClassId, subjectId = f.SubjectId, from = new DateOnly(f.Date.Year, f.Date.Month, 1).ToString("yyyy-MM-dd"), to = f.Date.ToString("yyyy-MM-dd") });
            }
            catch (RuleException ex) { ModelState.AddModelError("", ex.Message); }
            catch (DbUpdateException) { ModelState.AddModelError("", "Оценка уже изменена. Обновите страницу и повторите действие."); }
        }
        db.ChangeTracker.Clear();
        try { return View("Journal", await JournalModel(f.SchoolClassId, f.SubjectId, null, null, f)); }
        catch (RuleException) { return Forbid(); }
    }

    [HttpPost, Authorize(Roles = Roles.Teacher)]
    public async Task<IActionResult> DeleteGrade(int id, Guid version)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await service.DeleteGrade(id, version, Actor); TempData["Success"] = "Оценка удалена."; }
        catch (RuleException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateException) { TempData["Error"] = "Оценка уже изменена. Обновите страницу."; }
        return RedirectToAction(nameof(Journal));
    }

    [HttpGet, Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Grades(DateOnly? from, DateOnly? to)
    {
        var (start, end) = Period(from, to);
        if (end < start) { ModelState.AddModelError("", "Конец периода раньше начала."); end = start; }
        // Identity is always obtained from the authenticated session, never from a query parameter.
        var grades = await db.Grades.AsNoTracking().Include(x => x.Subject).Include(x => x.Teacher).Where(x => x.StudentId == Actor && x.Date >= start && x.Date <= end).OrderByDescending(x => x.Date).ToListAsync();
        var subjectIds = await db.Lessons.Where(l => db.Enrollments.Any(e => e.StudentId == Actor && e.SchoolClassId == l.SchoolClassId && e.Start <= end && (e.End == null || e.End > start))).Select(x => x.SubjectId).Distinct().ToListAsync();
        subjectIds.AddRange(grades.Select(x => x.SubjectId));
        return View(new MyGradesPage { From = start, To = end, Grades = grades, Subjects = await db.Subjects.AsNoTracking().Where(x => subjectIds.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync() });
    }

    private IQueryable<Homework> VisibleHomework()
    {
        var today = SchoolService.Today;
        return db.Homework.AsNoTracking().Include(x => x.Subject).Include(x => x.Teacher).Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear)
            .Where(h => h.AssignedDate <= today && db.Enrollments.Any(e => e.StudentId == Actor && e.SchoolClassId == h.SchoolClassId && e.Start <= h.DueDate && (e.End == null || e.End > h.DueDate)));
    }

    [HttpGet, Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Diary(DateOnly? date)
    {
        if (!ModelState.IsValid) return BadRequest("Некорректная дата.");
        var selected = date ?? SchoolService.Today;
        var e = await db.Enrollments.AsNoTracking().Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear)
            .SingleOrDefaultAsync(x => x.StudentId == Actor && x.Start <= selected && (x.End == null || x.End > selected) && x.SchoolClass.AcademicYear.Start <= selected && x.SchoolClass.AcademicYear.End >= selected);
        var model = new DiaryPage { Date = selected, SchoolClass = e?.SchoolClass };
        if (e != null)
        {
            var day = (int)selected.DayOfWeek;
            model.Lessons = await db.Lessons.AsNoTracking().Include(x => x.Subject).Include(x => x.Teacher).Where(x => x.SchoolClassId == e.SchoolClassId && x.Day == day).OrderBy(x => x.Number).ToListAsync();
            model.Grades = await db.Grades.AsNoTracking().Include(x => x.Subject).Where(x => x.StudentId == Actor && x.SchoolClassId == e.SchoolClassId && x.Date == selected).ToListAsync();
            model.Homework = await VisibleHomework().Where(x => x.SchoolClassId == e.SchoolClassId && x.DueDate == selected).OrderBy(x => x.Id).ToListAsync();
        }
        return View(model);
    }

    private async Task<HomeworkPage> HomeworkModel(bool showPast, HomeworkForm? form = null)
    {
        var today = SchoolService.Today;
        var teacher = User.IsInRole(Roles.Teacher);
        var query = teacher ? db.Homework.AsNoTracking().Include(x => x.Subject).Include(x => x.Teacher).Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear).Where(x => x.TeacherId == Actor) : VisibleHomework();
        if (!showPast) query = query.Where(x => x.DueDate >= today && x.SchoolClass.AcademicYear.IsCurrent);
        return new HomeworkPage {
            ShowPast = showPast, Form = form ?? new(), Items = await query.OrderBy(x => x.DueDate).ThenBy(x => x.Subject.Name).ToListAsync(),
            Assignments = teacher ? await db.Lessons.AsNoTracking().Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear).Include(x => x.Subject).Where(x => x.TeacherId == Actor && x.SchoolClass.AcademicYear.IsCurrent).OrderBy(x => x.SchoolClass.Parallel).ThenBy(x => x.SchoolClass.Letter).ToListAsync() : []
        };
    }

    [HttpGet, Authorize(Roles = Roles.Teacher + "," + Roles.Student)]
    public async Task<IActionResult> Homework(bool showPast = false, int? edit = null)
    {
        HomeworkForm? form = null;
        if (edit.HasValue)
        {
            if (!User.IsInRole(Roles.Teacher)) return Forbid();
            var h = await db.Homework.AsNoTracking().SingleOrDefaultAsync(x => x.Id == edit && x.TeacherId == Actor);
            if (h == null) return NotFound();
            form = new() { Id = h.Id, SchoolClassId = h.SchoolClassId, SubjectId = h.SubjectId, AssignedDate = h.AssignedDate, DueDate = h.DueDate, Text = h.Text, Version = h.Version };
        }
        return View(await HomeworkModel(showPast, form));
    }

    [HttpPost, Authorize(Roles = Roles.Teacher)]
    public async Task<IActionResult> SaveHomework(HomeworkForm f)
    {
        if (ModelState.IsValid)
        {
            try { await service.SaveHomework(f, Actor); TempData["Success"] = "Домашнее задание сохранено."; return RedirectToAction(nameof(Homework), new { showPast = f.DueDate < SchoolService.Today }); }
            catch (RuleException ex) { ModelState.AddModelError("", ex.Message); }
            catch (DbUpdateException) { ModelState.AddModelError("", "Задание уже изменено. Обновите страницу."); }
        }
        db.ChangeTracker.Clear();
        return View("Homework", await HomeworkModel(false, f));
    }

    [HttpPost, Authorize(Roles = Roles.Teacher)]
    public async Task<IActionResult> DeleteHomework(int id, Guid version)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await service.DeleteHomework(id, version, Actor); TempData["Success"] = "Задание удалено."; }
        catch (RuleException ex) { TempData["Error"] = ex.Message; }
        catch (DbUpdateException) { TempData["Error"] = "Задание уже изменено. Обновите страницу."; }
        return RedirectToAction(nameof(Homework));
    }

    [HttpGet, Authorize(Roles = Roles.Student + "," + Roles.Teacher)]
    public async Task<IActionResult> Timetable()
    {
        IQueryable<Lesson> query = db.Lessons.AsNoTracking().Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear).Include(x => x.Subject).Include(x => x.Teacher).Where(x => x.SchoolClass.AcademicYear.IsCurrent);
        if (User.IsInRole(Roles.Student))
        {
            var now = SchoolService.Today;
            var e = await db.Enrollments.AsNoTracking().Include(x => x.SchoolClass).SingleOrDefaultAsync(x => x.StudentId == Actor && x.Start <= now && (x.End == null || x.End > now) && x.SchoolClass.AcademicYear.IsCurrent);
            if (e == null) { ViewBag.Message = "Вы не зачислены в класс текущего учебного года. Обратитесь к администратору."; return View(new List<Lesson>()); }
            ViewBag.ClassName = e.SchoolClass.Name;
            query = query.Where(x => x.SchoolClassId == e.SchoolClassId);
        }
        else query = query.Where(x => x.TeacherId == Actor);
        return View(await query.OrderBy(x => x.Day).ThenBy(x => x.Number).ToListAsync());
    }
}
