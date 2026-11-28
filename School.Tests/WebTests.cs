using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using School.Web.Data;
using School.Web.Services;
using Xunit;

namespace School.Tests;

public sealed class SchoolFactory : WebApplicationFactory<Program>
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"school-test-{Guid.NewGuid():N}.db");
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?> {
            ["Database:Provider"] = "Sqlite", ["ConnectionStrings:Sqlite"] = $"Data Source={path};Pooling=False", ["Demo:Enabled"] = "true"
        }));
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(path)) File.Delete(path);
    }
}

public class WebTests : IClassFixture<SchoolFactory>
{
    private readonly SchoolFactory factory;
    public WebTests(SchoolFactory factory) { this.factory = factory; }
    private HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    private static string Token(string html) => WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    private async Task Login(HttpClient client, string login)
    {
        var html = await client.GetStringAsync("/Account/Login");
        var result = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string> { ["Login"] = login, ["Password"] = "School2026!", ["__RequestVerificationToken"] = Token(html) }));
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.DoesNotContain("Login", result.Headers.Location?.ToString() ?? "");
    }

    [Fact] public async Task AnonymousCannotOpenAdmin()
    { using var c = Client(); var r = await c.GetAsync("/Admin"); Assert.Equal(HttpStatusCode.Redirect, r.StatusCode); Assert.Contains("/Account/Login", r.Headers.Location!.ToString()); }

    [Fact] public async Task PostWithoutAntiforgeryIsRejected()
    { using var c = Client(); var r = await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string> { ["Login"] = "admin", ["Password"] = "School2026!" })); Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode); }

    [Theory] [InlineData("classes")] [InlineData("users")] [InlineData("years")] [InlineData("enrollments")] [InlineData("subjects")] [InlineData("lessons")] [InlineData("audit")]
    public async Task AdminPagesRender(string section)
    { using var c = Client(); await Login(c, "admin"); var r = await c.GetAsync($"/Admin?section={section}"); Assert.Equal(HttpStatusCode.OK, r.StatusCode); }

    [Fact] public async Task StudentCannotOpenAdminOrJournal()
    { using var c = Client(); await Login(c, "student"); foreach (var url in new[] { "/Admin", "/Study/Journal" }) { var r = await c.GetAsync(url); Assert.Equal(HttpStatusCode.Redirect, r.StatusCode); Assert.Contains("Denied", r.Headers.Location!.ToString()); } }

    [Fact] public async Task StudentSeesOnlyOwnGradesRegardlessOfQueryString()
    {
        using var c = Client(); await Login(c, "student");
        var own = await c.GetStringAsync("/Study/Grades");
        var manipulated = await c.GetStringAsync("/Study/Grades?studentId=999&userId=999");
        var ownDetails = own[own.IndexOf("Подробные оценки", StringComparison.Ordinal)..];
        var manipulatedDetails = manipulated[manipulated.IndexOf("Подробные оценки", StringComparison.Ordinal)..];
        Assert.Contains("grade-5", ownDetails); Assert.DoesNotContain("grade-4", ownDetails);
        Assert.Contains("grade-5", manipulatedDetails); Assert.DoesNotContain("grade-4", manipulatedDetails);
        Assert.Equal(Regex.Match(own, "<tbody>.*?</tbody>", RegexOptions.Singleline).Value,
            Regex.Match(manipulated, "<tbody>.*?</tbody>", RegexOptions.Singleline).Value);
    }

    [Theory] [InlineData("teacher", "/Study/Journal")] [InlineData("teacher", "/Study/Timetable")] [InlineData("student", "/Study/Timetable")]
    public async Task RolePagesRender(string login, string url)
    { using var c = Client(); await Login(c, login); Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(url)).StatusCode); }

    [Fact] public async Task TeacherCannotSelectForeignJournal()
    { using var c = Client(); await Login(c, "teacher"); var r = await c.GetAsync("/Study/Journal?classId=999&subjectId=999"); Assert.Equal(HttpStatusCode.Redirect, r.StatusCode); Assert.Contains("Denied", r.Headers.Location!.ToString()); }

    [Fact] public async Task UnknownLoginDoesNotCauseServerError()
    {
        using var c = Client(); var html = await c.GetStringAsync("/Account/Login");
        var r = await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string> { ["Login"] = "unknown", ["Password"] = "wrong", ["__RequestVerificationToken"] = Token(html) }));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [Theory] [InlineData("student", "/Study/Diary")] [InlineData("student", "/Study/Homework")] [InlineData("teacher", "/Study/Homework")]
    public async Task NewPagesRender(string login, string url)
    { using var c = Client(); await Login(c, login); Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(url)).StatusCode); }

    [Fact] public async Task HomeworkAppearsInStudentDiaryAndIsHiddenFromAnotherClass()
    {
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var lesson = await db.Lessons.AsNoTracking().FirstAsync(x => x.Teacher.Login == "teacher");
        var text = "HOMEWORK_" + Guid.NewGuid().ToString("N");
        var today = SchoolService.Today.ToString("yyyy-MM-dd");
        using var teacher = Client(); await Login(teacher, "teacher");
        var token = Token(await teacher.GetStringAsync("/Study/Homework"));
        var result = await teacher.PostAsync("/Study/SaveHomework", new FormUrlEncodedContent(new Dictionary<string, string> {
            ["SchoolClassId"] = lesson.SchoolClassId.ToString(), ["SubjectId"] = lesson.SubjectId.ToString(), ["AssignedDate"] = today, ["DueDate"] = today, ["Text"] = text, ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        using var student = Client(); await Login(student, "student");
        Assert.Contains(text, await student.GetStringAsync("/Study/Homework"));
        Assert.Contains(text, await student.GetStringAsync("/Study/Diary?date=" + today));
        var h = await db.Homework.AsNoTracking().SingleAsync(x => x.Text == text);
        var otherClass = await db.Classes.AsNoTracking().FirstAsync(x => x.Id != lesson.SchoolClassId);
        var foreignText = "FOREIGN_" + text;
        db.Homework.Add(new() { SchoolClassId = otherClass.Id, SubjectId = lesson.SubjectId, TeacherId = lesson.TeacherId, AssignedDate = SchoolService.Today, DueDate = SchoolService.Today, Text = foreignText });
        await db.SaveChangesAsync();
        Assert.DoesNotContain(foreignText, await student.GetStringAsync("/Study/Homework?showPast=true&studentId=999"));
        Assert.DoesNotContain(foreignText, await student.GetStringAsync("/Study/Diary?date=" + today));
        var denied = await student.PostAsync("/Study/SaveHomework", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(await student.GetStringAsync("/Study/Homework")) }));
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode); Assert.Contains("Denied", denied.Headers.Location!.ToString());
        using var otherTeacher = Client(); await Login(otherTeacher, "teacher2");
        Assert.Equal(HttpStatusCode.NotFound, (await otherTeacher.GetAsync($"/Study/Homework?edit={h.Id}")).StatusCode);
    }

    [Fact] public async Task FullWorkflowCreatesStudentEnrollsGradesEditsAndTransfers()
    {
        using var admin = Client(); await Login(admin, "admin");
        async Task<HttpResponseMessage> Post(HttpClient client, string page, string action, Dictionary<string, string> values)
        {
            values["__RequestVerificationToken"] = Token(await client.GetStringAsync(page));
            return await client.PostAsync(action, new FormUrlEncodedContent(values));
        }
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var login = "test_" + suffix;
        var created = await Post(admin, "/Admin?section=users", "/Admin/SaveUser", new() {
            ["Login"] = login, ["FullName"] = "Workflow Student", ["Role"] = "Student", ["Password"] = "School2026!", ["PersonalFileNumber"] = suffix, ["IsActive"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var student = await db.Users.AsNoTracking().SingleAsync(x => x.Login == login);
        var year = await db.AcademicYears.AsNoTracking().SingleAsync(x => x.IsCurrent);
        var classes = await db.Classes.AsNoTracking().Where(x => x.AcademicYearId == year.Id).OrderBy(x => x.Id).ToListAsync();
        var subject = await db.Subjects.AsNoTracking().SingleAsync(x => x.Name == "Математика");
        var today = SchoolService.Today;
        var start = today.AddDays(-2) >= year.Start ? today.AddDays(-2) : year.Start;
        var enrolled = await Post(admin, "/Admin?section=enrollments", "/Admin/Enroll", new() {
            ["StudentId"] = student.Id.ToString(), ["SchoolClassId"] = classes[0].Id.ToString(), ["Start"] = start.ToString("yyyy-MM-dd"), ["OrderNumber"] = "TEST-1"
        });
        Assert.Equal(HttpStatusCode.Redirect, enrolled.StatusCode);
        using var teacher = Client(); await Login(teacher, "teacher");
        var graded = await Post(teacher, "/Study/Journal", "/Study/SaveGrade", new() {
            ["StudentId"] = student.Id.ToString(), ["SchoolClassId"] = classes[0].Id.ToString(), ["SubjectId"] = subject.Id.ToString(), ["Date"] = start.ToString("yyyy-MM-dd"), ["Value"] = "5", ["WorkType"] = "Ответ на уроке"
        });
        Assert.Equal(HttpStatusCode.Redirect, graded.StatusCode);
        var grade = await db.Grades.AsNoTracking().SingleAsync(x => x.StudentId == student.Id);
        var edited = await Post(teacher, $"/Study/Journal?edit={grade.Id}", "/Study/SaveGrade", new() {
            ["Id"] = grade.Id.ToString(), ["Version"] = grade.Version.ToString(), ["StudentId"] = student.Id.ToString(), ["SchoolClassId"] = classes[0].Id.ToString(), ["SubjectId"] = subject.Id.ToString(), ["Date"] = start.ToString("yyyy-MM-dd"), ["Value"] = "4", ["WorkType"] = "Контрольная работа"
        });
        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        Assert.Equal(4, (await db.Grades.AsNoTracking().SingleAsync(x => x.Id == grade.Id)).Value);
        using var pupil = Client(); await Login(pupil, login);
        var html = await pupil.GetStringAsync($"/Study/Grades?from={start:yyyy-MM-dd}&to={today:yyyy-MM-dd}");
        var details = html[html.IndexOf("Подробные оценки", StringComparison.Ordinal)..];
        Assert.Contains("grade-4", details); Assert.DoesNotContain("grade-5", details);
        if (today > start)
        {
            var transferred = await Post(admin, "/Admin?section=enrollments", "/Admin/Enroll", new() {
                ["StudentId"] = student.Id.ToString(), ["SchoolClassId"] = classes[1].Id.ToString(), ["Start"] = today.ToString("yyyy-MM-dd"), ["OrderNumber"] = "TEST-2", ["Transfer"] = "true"
            });
            Assert.Equal(HttpStatusCode.Redirect, transferred.StatusCode);
            Assert.Equal(2, await db.Enrollments.CountAsync(x => x.StudentId == student.Id));
            Assert.Equal(classes[1].Id, (await db.Enrollments.AsNoTracking().SingleAsync(x => x.StudentId == student.Id && x.End == null)).SchoolClassId);
        }
    }
}
