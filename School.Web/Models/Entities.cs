using System.ComponentModel.DataAnnotations;

namespace School.Web.Models;

public static class Roles
{
    public const string Admin = "Admin", Teacher = "Teacher", Student = "Student";
    public static string Label(string role) => role switch { Admin => "Администратор", Teacher => "Учитель", Student => "Ученик", _ => role };
}

public class User
{
    public int Id { get; set; }
    [MaxLength(64)] public string Login { get; set; } = "";
    [MaxLength(64)] public string NormalizedLogin { get; set; } = "";
    [MaxLength(500)] public string PasswordHash { get; set; } = "";
    [MaxLength(150)] public string FullName { get; set; } = "";
    [MaxLength(16)] public string Role { get; set; } = Roles.Student;
    public bool IsActive { get; set; } = true;
    public int FailedAttempts { get; set; }
    public DateTime? LockoutUntilUtc { get; set; }
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString();
    [MaxLength(32)] public string? Phone { get; set; }
    [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(50)] public string? PersonalFileNumber { get; set; }
    public DateOnly? BirthDate { get; set; }
}

public class AcademicYear
{
    public int Id { get; set; }
    [MaxLength(30)] public string Name { get; set; } = "";
    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }
    public bool IsCurrent { get; set; }
    public string State => IsCurrent ? "Текущий" : End < DateOnly.FromDateTime(DateTime.Today) ? "Архивный" : "Неактивный";
}

public class SchoolClass
{
    public int Id { get; set; }
    public int AcademicYearId { get; set; }
    public AcademicYear AcademicYear { get; set; } = null!;
    public int Parallel { get; set; }
    [MaxLength(3)] public string Letter { get; set; } = "";
    public int Capacity { get; set; }
    public int? FormTeacherId { get; set; }
    public User? FormTeacher { get; set; }
    public string Name => $"{Parallel} «{Letter}»";
}

public class Enrollment
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public User Student { get; set; } = null!;
    public int SchoolClassId { get; set; }
    public SchoolClass SchoolClass { get; set; } = null!;
    public DateOnly Start { get; set; }
    [MaxLength(100)] public string OrderNumber { get; set; } = "";
    // End is exclusive: on this date the student no longer belongs to this class.
    public DateOnly? End { get; set; }
    [MaxLength(300)] public string? LeavingReason { get; set; }
}

public class Subject
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(30)] public string ShortName { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class Lesson
{
    public int Id { get; set; }
    public int SchoolClassId { get; set; }
    public SchoolClass SchoolClass { get; set; } = null!;
    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
    public int TeacherId { get; set; }
    public User Teacher { get; set; } = null!;
    public int Day { get; set; }
    public int Number { get; set; }
    [MaxLength(20)] public string Room { get; set; } = "";
}

public class Grade
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public User Student { get; set; } = null!;
    public int SchoolClassId { get; set; }
    public SchoolClass SchoolClass { get; set; } = null!;
    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
    public int TeacherId { get; set; }
    public User Teacher { get; set; } = null!;
    public DateOnly Date { get; set; }
    public int Value { get; set; }
    [MaxLength(40)] public string WorkType { get; set; } = "Ответ на уроке";
    [MaxLength(500)] public string? Comment { get; set; }
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class Homework
{
    public int Id { get; set; }
    public int SchoolClassId { get; set; }
    public SchoolClass SchoolClass { get; set; } = null!;
    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
    public int TeacherId { get; set; }
    public User Teacher { get; set; } = null!;
    public DateOnly AssignedDate { get; set; }
    public DateOnly DueDate { get; set; }
    [MaxLength(4000)] public string Text { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class AuditEntry
{
    public int Id { get; set; }
    public DateTime AtUtc { get; set; } = DateTime.UtcNow;
    public int? ActorId { get; set; }
    [MaxLength(1000)] public string Action { get; set; } = "";
}
