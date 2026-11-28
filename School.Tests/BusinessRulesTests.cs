using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using School.Web.Data;
using School.Web.Models;
using School.Web.Services;
using Xunit;

namespace School.Tests;

public sealed class BusinessRulesTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly SchoolDbContext db;
    private readonly SchoolService service;
    private readonly AcademicYear year;
    private readonly SchoolClass c1, c2;
    private readonly User teacher, otherTeacher, student, secondStudent;
    private readonly Subject subject;

    public BusinessRulesTests()
    {
        connection.Open();
        db = new(new DbContextOptionsBuilder<SchoolDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        service = new(db, new PasswordHasher<User>());
        teacher = new() { Login = "teacher", NormalizedLogin = "TEACHER", FullName = "Teacher", Role = Roles.Teacher };
        otherTeacher = new() { Login = "other", NormalizedLogin = "OTHER", FullName = "Other", Role = Roles.Teacher };
        student = new() { Login = "student", NormalizedLogin = "STUDENT", FullName = "Student", Role = Roles.Student };
        secondStudent = new() { Login = "second", NormalizedLogin = "SECOND", FullName = "Second", Role = Roles.Student };
        year = new() { Name = "Test", Start = SchoolService.Today.AddDays(-100), End = SchoolService.Today.AddDays(100), IsCurrent = true };
        subject = new() { Name = "Math", ShortName = "M" };
        db.AddRange(teacher, otherTeacher, student, secondStudent, year, subject); db.SaveChanges();
        c1 = new() { AcademicYearId = year.Id, Parallel = 7, Letter = "А", Capacity = 1, FormTeacherId = teacher.Id };
        c2 = new() { AcademicYearId = year.Id, Parallel = 7, Letter = "Б", Capacity = 30 };
        db.AddRange(c1, c2); db.SaveChanges();
        db.Enrollments.Add(new() { StudentId = student.Id, SchoolClassId = c1.Id, Start = year.Start, OrderNumber = "1" });
        db.Lessons.Add(new() { SchoolClassId = c1.Id, SubjectId = subject.Id, TeacherId = teacher.Id, Day = 1, Number = 1, Room = "101" }); db.SaveChanges();
    }

    private GradeForm Grade() => new() { StudentId = student.Id, SchoolClassId = c1.Id, SubjectId = subject.Id, Date = SchoolService.Today, Value = 5 };

    [Fact] public async Task GradeIsSavedAndAudited()
    { await service.SaveGrade(Grade(), teacher.Id); Assert.Equal(5, (await db.Grades.SingleAsync()).Value); Assert.Single(await db.AuditEntries.ToListAsync()); }

    [Fact] public async Task ForeignTeacherCannotGrade()
    { await Assert.ThrowsAsync<RuleException>(() => service.SaveGrade(Grade(), otherTeacher.Id)); Assert.Empty(db.Grades); }

    [Theory] [InlineData(1)] [InlineData(6)]
    public async Task InvalidGradeIsRejected(int value)
    { var f = Grade(); f.Value = value; await Assert.ThrowsAsync<RuleException>(() => service.SaveGrade(f, teacher.Id)); }

    [Fact] public async Task FutureGradeIsRejected()
    { var f = Grade(); f.Date = SchoolService.Today.AddDays(1); await Assert.ThrowsAsync<RuleException>(() => service.SaveGrade(f, teacher.Id)); }

    [Fact] public async Task GradeBeforeEnrollmentIsRejected()
    { var f = Grade(); f.StudentId = secondStudent.Id; await Assert.ThrowsAsync<RuleException>(() => service.SaveGrade(f, teacher.Id)); }

    [Fact] public async Task FullClassRejectsEnrollment()
    { await Assert.ThrowsAsync<RuleException>(() => service.Enroll(new() { StudentId = secondStudent.Id, SchoolClassId = c1.Id, Start = SchoolService.Today, OrderNumber = "2" }, teacher.Id)); }

    [Fact] public async Task DuplicateActiveEnrollmentIsRejected()
    { await Assert.ThrowsAsync<RuleException>(() => service.Enroll(new() { StudentId = student.Id, SchoolClassId = c2.Id, Start = SchoolService.Today, OrderNumber = "2" }, teacher.Id)); }

    [Fact] public async Task TransferPreservesHistory()
    {
        await service.Enroll(new() { StudentId = student.Id, SchoolClassId = c2.Id, Start = SchoolService.Today, OrderNumber = "2", Transfer = true }, teacher.Id);
        var history = await db.Enrollments.OrderBy(x => x.Id).ToListAsync();
        Assert.Equal(2, history.Count); Assert.Equal(SchoolService.Today, history[0].End); Assert.Null(history[1].End); Assert.Equal(c2.Id, history[1].SchoolClassId);
    }

    [Fact] public async Task FailedTransferRollsBackOldEnrollment()
    {
        c2.Capacity = 1; db.Enrollments.Add(new() { StudentId = secondStudent.Id, SchoolClassId = c2.Id, Start = year.Start, OrderNumber = "2" }); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<RuleException>(() => service.Enroll(new() { StudentId = student.Id, SchoolClassId = c2.Id, Start = SchoolService.Today, OrderNumber = "3", Transfer = true }, teacher.Id));
        db.ChangeTracker.Clear();
        Assert.Null((await db.Enrollments.SingleAsync(x => x.StudentId == student.Id)).End);
    }

    [Fact] public async Task TeacherConflictIsRejected()
    { await Assert.ThrowsAsync<RuleException>(() => service.SaveLesson(new() { SchoolClassId = c2.Id, SubjectId = subject.Id, TeacherId = teacher.Id, Day = 1, Number = 1, Room = "102" }, teacher.Id)); }

    [Fact] public async Task RoomConflictIsRejected()
    { await Assert.ThrowsAsync<RuleException>(() => service.SaveLesson(new() { SchoolClassId = c2.Id, SubjectId = subject.Id, TeacherId = otherTeacher.Id, Day = 1, Number = 1, Room = "101" }, teacher.Id)); }

    [Fact] public async Task ClassConflictIsRejected()
    { await Assert.ThrowsAsync<RuleException>(() => service.SaveLesson(new() { SchoolClassId = c1.Id, SubjectId = subject.Id, TeacherId = otherTeacher.Id, Day = 1, Number = 1, Room = "102" }, teacher.Id)); }

    [Fact] public async Task DuplicateFormTeacherIsRejected()
    { await Assert.ThrowsAsync<RuleException>(() => service.SaveClass(new() { Id = c2.Id, AcademicYearId = year.Id, Parallel = c2.Parallel, Letter = c2.Letter, Capacity = 30, FormTeacherId = teacher.Id }, teacher.Id)); }

    [Fact] public async Task LinkedClassCannotBeDeleted()
    { await Assert.ThrowsAsync<RuleException>(() => service.DeleteClass(c1.Id, teacher.Id)); }

    [Fact] public async Task ArchiveIsReadOnly()
    { year.IsCurrent = false; await db.SaveChangesAsync(); await Assert.ThrowsAsync<RuleException>(() => service.SaveGrade(Grade(), teacher.Id)); }

    [Fact] public async Task GradeEditRequiresCurrentVersion()
    {
        await service.SaveGrade(Grade(), teacher.Id);
        var g = await db.Grades.SingleAsync(); var f = Grade(); f.Id = g.Id; f.Version = Guid.NewGuid();
        await Assert.ThrowsAsync<RuleException>(() => service.SaveGrade(f, teacher.Id));
    }

    [Fact] public async Task OtherTeacherCannotDeleteGrade()
    { await service.SaveGrade(Grade(), teacher.Id); var g = await db.Grades.SingleAsync(); await Assert.ThrowsAsync<RuleException>(() => service.DeleteGrade(g.Id, g.Version, otherTeacher.Id)); }

    [Fact] public async Task WithdrawalCannotInvalidateGrades()
    { await service.SaveGrade(Grade(), teacher.Id); var e = await db.Enrollments.SingleAsync(); await Assert.ThrowsAsync<RuleException>(() => service.Withdraw(e.Id, SchoolService.Today, "Приказ", teacher.Id)); }

    [Fact] public async Task CurrentYearSwitchIsAtomic()
    {
        await service.SaveYear(new() { Name = "Next", Start = year.End.AddDays(1), End = year.End.AddDays(365), IsCurrent = true }, teacher.Id);
        Assert.Single(await db.AcademicYears.Where(x => x.IsCurrent).ToListAsync());
        Assert.False((await db.AcademicYears.FindAsync(year.Id))!.IsCurrent);
    }

    private HomeworkForm HomeworkForm() => new() { SchoolClassId = c1.Id, SubjectId = subject.Id, AssignedDate = SchoolService.Today, DueDate = SchoolService.Today.AddDays(1), Text = "Страница 12, упражнение 3" };

    [Fact] public async Task HomeworkIsSavedAndAudited()
    { await service.SaveHomework(HomeworkForm(), teacher.Id); Assert.Single(await db.Homework.ToListAsync()); Assert.Single(await db.AuditEntries.ToListAsync()); }

    [Fact] public async Task OtherTeacherCannotAssignHomework()
    { await Assert.ThrowsAsync<RuleException>(() => service.SaveHomework(HomeworkForm(), otherTeacher.Id)); Assert.Empty(db.Homework); }

    [Fact] public async Task HomeworkCannotBeDueBeforeAssignment()
    { var f = HomeworkForm(); f.DueDate = f.AssignedDate.AddDays(-1); await Assert.ThrowsAsync<RuleException>(() => service.SaveHomework(f, teacher.Id)); }

    [Fact] public async Task EmptyHomeworkIsRejected()
    { var f = HomeworkForm(); f.Text = "   "; await Assert.ThrowsAsync<RuleException>(() => service.SaveHomework(f, teacher.Id)); }

    [Fact] public async Task HomeworkOutsideYearIsRejected()
    { var f = HomeworkForm(); f.DueDate = year.End.AddDays(1); await Assert.ThrowsAsync<RuleException>(() => service.SaveHomework(f, teacher.Id)); }

    [Fact] public async Task HomeworkCannotBeIssuedInFuture()
    { var f = HomeworkForm(); f.AssignedDate = SchoolService.Today.AddDays(1); await Assert.ThrowsAsync<RuleException>(() => service.SaveHomework(f, teacher.Id)); }

    [Fact] public async Task OtherTeacherCannotDeleteHomework()
    { await service.SaveHomework(HomeworkForm(), teacher.Id); var h = await db.Homework.SingleAsync(); await Assert.ThrowsAsync<RuleException>(() => service.DeleteHomework(h.Id, h.Version, otherTeacher.Id)); }

    [Fact] public async Task HomeworkVersionProtectsEdits()
    { await service.SaveHomework(HomeworkForm(), teacher.Id); var f = HomeworkForm(); f.Id = (await db.Homework.SingleAsync()).Id; f.Version = Guid.NewGuid(); await Assert.ThrowsAsync<RuleException>(() => service.SaveHomework(f, teacher.Id)); }

    [Fact] public async Task DatabaseUpgradePreservesExistingDataAndIsRepeatable()
    {
        await db.Database.ExecuteSqlRawAsync("DROP TABLE Homework");
        await DatabaseUpgrade.ApplyAsync(db); await DatabaseUpgrade.ApplyAsync(db);
        Assert.Equal(4, await db.Users.CountAsync()); Assert.Single(await db.Enrollments.ToListAsync());
        await service.SaveHomework(HomeworkForm(), teacher.Id); Assert.Single(await db.Homework.ToListAsync());
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
}
