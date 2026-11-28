using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using School.Web.Models;
using School.Web.Services;

namespace School.Web.Data;

public static class Seed
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config)
    {
        var db = services.GetRequiredService<SchoolDbContext>();
        await db.Database.EnsureCreatedAsync();
        await DatabaseUpgrade.ApplyAsync(db);
        if (await db.Users.AnyAsync()) return;
        var demo = config.GetValue<bool>("Demo:Enabled");
        var password = demo ? "School2026!" : config["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 && !demo)
            throw new InvalidOperationException("Задайте Bootstrap__AdminPassword (не менее 12 символов) либо включите Demo__Enabled для учебного запуска.");
        var hasher = services.GetRequiredService<IPasswordHasher<User>>();
        User Make(string login, string name, string role, string? file = null)
        {
            var u = new User { Login = login, NormalizedLogin = login.ToUpperInvariant(), FullName = name, Role = role, PersonalFileNumber = file, BirthDate = role == Roles.Student ? new DateOnly(2013, 4, 12) : null };
            u.PasswordHash = hasher.HashPassword(u, password);
            db.Users.Add(u); return u;
        }
        Make("admin", "Захарова Анастасия — администратор", Roles.Admin);
        if (!demo) { await db.SaveChangesAsync(); return; }
        var teacher = Make("teacher", "Соколова Мария Андреевна", Roles.Teacher);
        var teacher2 = Make("teacher2", "Орлов Алексей Игоревич", Roles.Teacher);
        var student = Make("student", "Иванова Анна Дмитриевна", Roles.Student, "ЛД-001");
        var student2 = Make("student2", "Петров Михаил Сергеевич", Roles.Student, "ЛД-002");
        var today = SchoolService.Today;
        var startYear = today.Month >= 9 ? today.Year : today.Year - 1;
        var year = new AcademicYear { Name = $"{startYear}/{startYear + 1}", Start = new(startYear, 9, 1), End = new(startYear + 1, 8, 31), IsCurrent = true };
        db.AcademicYears.Add(year);
        var math = new Subject { Name = "Математика", ShortName = "Матем." };
        var russian = new Subject { Name = "Русский язык", ShortName = "Рус. яз." };
        db.Subjects.AddRange(math, russian);
        await db.SaveChangesAsync();
        var c = new SchoolClass { AcademicYearId = year.Id, Parallel = 7, Letter = "А", Capacity = 30, FormTeacherId = teacher.Id };
        var c2 = new SchoolClass { AcademicYearId = year.Id, Parallel = 7, Letter = "Б", Capacity = 25, FormTeacherId = teacher2.Id };
        db.Classes.AddRange(c, c2); await db.SaveChangesAsync();
        db.Enrollments.AddRange(new Enrollment { StudentId = student.Id, SchoolClassId = c.Id, Start = year.Start, OrderNumber = "01-У" }, new Enrollment { StudentId = student2.Id, SchoolClassId = c.Id, Start = year.Start, OrderNumber = "01-У" });
        foreach (var day in new[] { 1, 2, 3, 4, 5 })
        {
            db.Lessons.Add(new() { SchoolClassId = c.Id, SubjectId = math.Id, TeacherId = teacher.Id, Day = day, Number = 1, Room = "201" });
            db.Lessons.Add(new() { SchoolClassId = c.Id, SubjectId = russian.Id, TeacherId = teacher2.Id, Day = day, Number = 2, Room = "202" });
        }
        foreach (var (s, value) in new[] { (student, 5), (student2, 4) })
            db.Grades.Add(new() { StudentId = s.Id, SchoolClassId = c.Id, SubjectId = math.Id, TeacherId = teacher.Id, Date = today, Value = value, WorkType = "Ответ на уроке", Comment = "Демонстрационная оценка" });
        db.AuditEntries.Add(new() { Action = "Созданы демонстрационные данные (все имена вымышлены)." });
        await db.SaveChangesAsync();
    }
}
