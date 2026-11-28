using Microsoft.EntityFrameworkCore;
using School.Web.Models;

namespace School.Web.Data;

public class SchoolDbContext(DbContextOptions<SchoolDbContext> options) : DbContext(options)
{
    public DbSet<Homework> Homework => Set<Homework>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<User>().ToTable(t => t.HasCheckConstraint("CK_User_Role", "[Role] IN ('Admin', 'Teacher', 'Student')"));
        m.Entity<AcademicYear>().ToTable(t => t.HasCheckConstraint("CK_Year_Dates", "[End] > [Start]"));
        m.Entity<SchoolClass>().ToTable(t => { t.HasCheckConstraint("CK_Class_Parallel", "[Parallel] BETWEEN 1 AND 11"); t.HasCheckConstraint("CK_Class_Capacity", "[Capacity] BETWEEN 1 AND 50"); });
        m.Entity<Enrollment>().ToTable(t => t.HasCheckConstraint("CK_Enrollment_Dates", "[End] IS NULL OR [End] > [Start]"));
        m.Entity<Lesson>().ToTable(t => { t.HasCheckConstraint("CK_Lesson_Day", "[Day] BETWEEN 1 AND 6"); t.HasCheckConstraint("CK_Lesson_Number", "[Number] BETWEEN 1 AND 10"); });
        m.Entity<Grade>().ToTable(t => t.HasCheckConstraint("CK_Grade_Value", "[Value] BETWEEN 2 AND 5"));
        m.Entity<User>().HasIndex(x => x.NormalizedLogin).IsUnique();
        m.Entity<User>().HasIndex(x => x.PersonalFileNumber).IsUnique().HasFilter("[PersonalFileNumber] IS NOT NULL");
        m.Entity<AcademicYear>().HasIndex(x => x.Name).IsUnique();
        m.Entity<AcademicYear>().HasIndex(x => x.IsCurrent).IsUnique().HasFilter("[IsCurrent] = 1");
        m.Entity<SchoolClass>().Ignore(x => x.Name);
        m.Entity<AcademicYear>().Ignore(x => x.State);
        m.Entity<SchoolClass>().HasIndex(x => new { x.AcademicYearId, x.Parallel, x.Letter }).IsUnique();
        m.Entity<SchoolClass>().HasIndex(x => new { x.AcademicYearId, x.FormTeacherId }).IsUnique().HasFilter("[FormTeacherId] IS NOT NULL");
        m.Entity<Enrollment>().HasIndex(x => x.StudentId).IsUnique().HasFilter("[End] IS NULL");
        m.Entity<Subject>().HasIndex(x => x.Name).IsUnique();
        m.Entity<Lesson>().HasIndex(x => new { x.SchoolClassId, x.Day, x.Number }).IsUnique();
        m.Entity<Homework>().Property(x => x.Version).IsConcurrencyToken();
        m.Entity<Homework>().HasIndex(x => new { x.SchoolClassId, x.DueDate });
        m.Entity<Homework>().ToTable(t => t.HasCheckConstraint("CK_Homework_Dates", "[DueDate] >= [AssignedDate]"));
        m.Entity<Grade>().Property(x => x.Version).IsConcurrencyToken();
        m.Entity<Grade>().HasIndex(x => new { x.StudentId, x.Date });
        foreach (var fk in m.Model.GetEntityTypes().SelectMany(x => x.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
