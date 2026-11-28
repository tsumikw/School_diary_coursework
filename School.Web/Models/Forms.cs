using System.ComponentModel.DataAnnotations;

namespace School.Web.Models;

public class LoginForm
{
    [Required(ErrorMessage = "Введите логин"), StringLength(64)] public string Login { get; set; } = "";
    [Required(ErrorMessage = "Введите пароль"), StringLength(128)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class PasswordForm
{
    [Required] public string CurrentPassword { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8)] public string NewPassword { get; set; } = "";
    [Compare(nameof(NewPassword), ErrorMessage = "Пароли не совпадают")] public string ConfirmPassword { get; set; } = "";
}

public class UserForm
{
    public int Id { get; set; }
    [Required, RegularExpression(@"[A-Za-z0-9_.-]{3,64}", ErrorMessage = "Логин: 3–64 латинских символа, цифры, _, . или -")] public string Login { get; set; } = "";
    [Required, StringLength(150)] public string FullName { get; set; } = "";
    [Required] public string Role { get; set; } = Roles.Student;
    [StringLength(128, MinimumLength = 8)] public string? Password { get; set; }
    public bool IsActive { get; set; } = true;
    [Phone, StringLength(32)] public string? Phone { get; set; }
    [EmailAddress, StringLength(150)] public string? Email { get; set; }
    [StringLength(50)] public string? PersonalFileNumber { get; set; }
    public DateOnly? BirthDate { get; set; }
}

public class YearForm
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Name { get; set; } = "";
    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }
    public bool IsCurrent { get; set; }
}

public class ClassForm
{
    public int Id { get; set; }
    public int AcademicYearId { get; set; }
    [Range(1, 11)] public int Parallel { get; set; } = 5;
    [Required, RegularExpression(@"[А-ЯЁA-Z]{1,3}", ErrorMessage = "Литера: 1–3 заглавные буквы")] public string Letter { get; set; } = "А";
    [Range(1, 50)] public int Capacity { get; set; } = 30;
    public int? FormTeacherId { get; set; }
}

public class EnrollmentForm
{
    public int StudentId { get; set; }
    public int SchoolClassId { get; set; }
    public DateOnly Start { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [Required, StringLength(100)] public string OrderNumber { get; set; } = "";
    public bool Transfer { get; set; }
}

public class SubjectForm
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(30)] public string ShortName { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class LessonForm
{
    public int Id { get; set; }
    public int SchoolClassId { get; set; }
    public int SubjectId { get; set; }
    public int TeacherId { get; set; }
    [Range(1, 6)] public int Day { get; set; } = 1;
    [Range(1, 10)] public int Number { get; set; } = 1;
    [Required, StringLength(20)] public string Room { get; set; } = "";
}

public class GradeForm
{
    public int Id { get; set; }
    public int SchoolClassId { get; set; }
    public int SubjectId { get; set; }
    public int StudentId { get; set; }
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [Range(2, 5)] public int Value { get; set; } = 5;
    [Required, StringLength(40)] public string WorkType { get; set; } = "Ответ на уроке";
    [StringLength(500)] public string? Comment { get; set; }
    public Guid Version { get; set; }
}

public class AdminPage
{
    public string Section { get; set; } = "classes";
    public int? YearId { get; set; }
    public List<User> Users { get; set; } = [];
    public List<AcademicYear> Years { get; set; } = [];
    public List<SchoolClass> Classes { get; set; } = [];
    public List<Enrollment> Enrollments { get; set; } = [];
    public List<Subject> Subjects { get; set; } = [];
    public List<Lesson> Lessons { get; set; } = [];
    public List<AuditEntry> Audit { get; set; } = [];
    public object? Form { get; set; }
    public bool Editable => Years.Any(x => x.Id == YearId && x.IsCurrent);
}

public class JournalPage
{
    public List<Lesson> Assignments { get; set; } = [];
    public int ClassId { get; set; }
    public int SubjectId { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public List<Enrollment> Students { get; set; } = [];
    public List<Grade> Grades { get; set; } = [];
    public GradeForm Form { get; set; } = new();
}

public class MyGradesPage
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public List<Grade> Grades { get; set; } = [];
    public List<Subject> Subjects { get; set; } = [];
}

public class HomeworkForm
{
    public int Id { get; set; }
    public int SchoolClassId { get; set; }
    public int SubjectId { get; set; }
    public DateOnly AssignedDate { get; set; } = School.Web.Services.SchoolService.Today;
    public DateOnly DueDate { get; set; } = School.Web.Services.SchoolService.Today.AddDays(1);
    [Required(ErrorMessage = "Введите текст домашнего задания"), StringLength(4000)]
    public string Text { get; set; } = "";
    public Guid Version { get; set; }
}

public class HomeworkPage
{
    public HomeworkForm Form { get; set; } = new();
    public List<Lesson> Assignments { get; set; } = [];
    public List<Homework> Items { get; set; } = [];
    public bool ShowPast { get; set; }
}

public class DiaryPage
{
    public DateOnly Date { get; set; }
    public SchoolClass? SchoolClass { get; set; }
    public List<Lesson> Lessons { get; set; } = [];
    public List<Grade> Grades { get; set; } = [];
    public List<Homework> Homework { get; set; } = [];
}
