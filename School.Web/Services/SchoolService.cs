using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using School.Web.Data;
using School.Web.Models;

namespace School.Web.Services;

public class RuleException(string message) : Exception(message);

public class SchoolService(SchoolDbContext db, IPasswordHasher<User> hasher)
{
    public static readonly string[] WorkTypes = ["Ответ на уроке", "Самостоятельная работа", "Контрольная работа", "Домашняя работа"];
    public static readonly string[] Days = ["", "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота"];
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    private void Require(bool condition, string message) { if (!condition) throw new RuleException(message); }
    private void Audit(int actor, string action) => db.AuditEntries.Add(new() { ActorId = actor, Action = action });
    private async Task<SchoolClass> EditableClass(int id)
    {
        var c = await db.Classes.Include(x => x.AcademicYear).SingleOrDefaultAsync(x => x.Id == id);
        Require(c != null, "Класс не найден.");
        Require(c!.AcademicYear.IsCurrent, "Изменения разрешены только в текущем учебном году.");
        return c;
    }

    public async Task SaveUser(UserForm f, int actor)
    {
        Require(new[] { Roles.Admin, Roles.Teacher, Roles.Student }.Contains(f.Role), "Неизвестная роль.");
        var login = f.Login.Trim();
        Require(!await db.Users.AnyAsync(x => x.Id != f.Id && x.NormalizedLogin == login.ToUpperInvariant()), "Логин уже занят.");
        var u = f.Id == 0 ? new User() : await db.Users.FindAsync(f.Id) ?? throw new RuleException("Пользователь не найден.");
        Require(f.Id != actor || (f.IsActive && f.Role == Roles.Admin), "Нельзя заблокировать себя или снять с себя роль администратора.");
        Require(f.Id == 0 || u.Role == f.Role, "Роль существующего пользователя не изменяется: создайте другую учётную запись.");
        Require(f.Id != 0 || !string.IsNullOrWhiteSpace(f.Password), "Для нового пользователя нужен пароль.");
        Require(f.Password == null || f.Password.Length >= 8, "Пароль должен содержать не менее 8 символов.");
        Require(f.BirthDate == null || f.BirthDate < Today, "Дата рождения должна быть в прошлом.");
        Require(f.Role != Roles.Student || !string.IsNullOrWhiteSpace(f.PersonalFileNumber), "Укажите номер личного дела ученика.");
        var file = string.IsNullOrWhiteSpace(f.PersonalFileNumber) ? null : f.PersonalFileNumber.Trim();
        Require(file == null || !await db.Users.AnyAsync(x => x.Id != f.Id && x.PersonalFileNumber == file), "Номер личного дела уже используется.");
        u.Login = login; u.NormalizedLogin = login.ToUpperInvariant(); u.FullName = f.FullName.Trim(); u.Role = f.Role;
        u.IsActive = f.IsActive; u.Phone = f.Phone; u.Email = f.Email; u.PersonalFileNumber = f.Role == Roles.Student ? file : null; u.BirthDate = f.BirthDate;
        u.SecurityStamp = Guid.NewGuid().ToString();
        if (!string.IsNullOrWhiteSpace(f.Password)) { u.PasswordHash = hasher.HashPassword(u, f.Password); u.FailedAttempts = 0; u.LockoutUntilUtc = null; }
        if (f.Id == 0) db.Users.Add(u);
        Audit(actor, $"Сохранение пользователя {login}");
        await db.SaveChangesAsync();
    }

    public async Task SaveYear(YearForm f, int actor)
    {
        Require(f.End > f.Start, "Конец учебного года должен быть позже начала.");
        Require(f.End.DayNumber - f.Start.DayNumber <= 366, "Учебный год не может быть длиннее 366 дней.");
        Require(!await db.AcademicYears.AnyAsync(x => x.Id != f.Id && x.Name == f.Name.Trim()), "Такое название учебного года уже есть.");
        Require(!await db.AcademicYears.AnyAsync(x => x.Id != f.Id && x.Start <= f.End && x.End >= f.Start), "Периоды учебных лет не должны пересекаться.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var y = f.Id == 0 ? new AcademicYear() : await db.AcademicYears.FindAsync(f.Id) ?? throw new RuleException("Учебный год не найден.");
        Require(f.Id == 0 || !await db.Classes.AnyAsync(x => x.AcademicYearId == f.Id) || (y.Start == f.Start && y.End == f.End), "Нельзя менять даты года, для которого уже созданы классы.");
        if (f.IsCurrent)
        {
            var current = await db.AcademicYears.Where(x => x.IsCurrent).ToListAsync();
            foreach (var item in current) item.IsCurrent = false;
            await db.SaveChangesAsync();
        }
        else Require(!y.IsCurrent, "Чтобы сменить текущий год, сделайте текущим другой год.");
        y.Name = f.Name.Trim(); y.Start = f.Start; y.End = f.End; y.IsCurrent = f.IsCurrent;
        if (f.Id == 0) db.AcademicYears.Add(y);
        Audit(actor, $"Сохранение учебного года {y.Name}");
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task SaveClass(ClassForm f, int actor)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        Require(await db.AcademicYears.AnyAsync(x => x.Id == f.AcademicYearId && x.IsCurrent), "Выберите текущий учебный год.");
        var c = f.Id == 0 ? new SchoolClass() : await EditableClass(f.Id);
        Require(f.Id == 0 || c.AcademicYearId == f.AcademicYearId, "Нельзя переместить класс в другой учебный год.");
        Require(!await db.Classes.AnyAsync(x => x.Id != f.Id && x.AcademicYearId == f.AcademicYearId && x.Parallel == f.Parallel && x.Letter == f.Letter), "Такой класс уже существует.");
        if (f.FormTeacherId.HasValue)
        {
            Require(await db.Users.AnyAsync(x => x.Id == f.FormTeacherId && x.Role == Roles.Teacher && x.IsActive), "Выберите действующего учителя.");
            Require(!await db.Classes.AnyAsync(x => x.Id != f.Id && x.AcademicYearId == f.AcademicYearId && x.FormTeacherId == f.FormTeacherId), "Учитель уже руководит другим классом этого учебного года.");
        }
        Require(await db.Enrollments.CountAsync(x => x.SchoolClassId == f.Id && x.Start <= Today && (x.End == null || x.End > Today)) <= f.Capacity, "Вместимость меньше текущего числа учеников.");
        c.AcademicYearId = f.AcademicYearId; c.Parallel = f.Parallel; c.Letter = f.Letter; c.Capacity = f.Capacity; c.FormTeacherId = f.FormTeacherId;
        if (f.Id == 0) db.Classes.Add(c);
        Audit(actor, $"Сохранение класса {c.Name}"); await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task DeleteClass(int id, int actor)
    {
        var c = await EditableClass(id);
        Require(!await db.Enrollments.AnyAsync(x => x.SchoolClassId == id) && !await db.Lessons.AnyAsync(x => x.SchoolClassId == id) && !await db.Grades.AnyAsync(x => x.SchoolClassId == id) && !await db.Homework.AnyAsync(x => x.SchoolClassId == id), "Класс связан с историей обучения, оценками, заданиями или расписанием и не может быть удалён.");
        db.Classes.Remove(c); Audit(actor, $"Удалён класс {c.Name}"); await db.SaveChangesAsync();
    }

    public async Task Enroll(EnrollmentForm f, int actor)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var c = await EditableClass(f.SchoolClassId);
        Require(f.Start >= c.AcademicYear.Start && f.Start <= c.AcademicYear.End && f.Start <= Today, "Дата зачисления должна входить в учебный год и не быть в будущем.");
        Require(await db.Users.AnyAsync(x => x.Id == f.StudentId && x.Role == Roles.Student && x.IsActive), "Выберите действующего ученика.");
        var open = await db.Enrollments.Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear).SingleOrDefaultAsync(x => x.StudentId == f.StudentId && x.End == null);
        if (open != null)
        {
            Require(f.Transfer, "У ученика уже есть незакрытое зачисление. Используйте перевод.");
            Require(open.SchoolClassId != f.SchoolClassId, "Ученик уже находится в этом классе.");
            Require(f.Start > open.Start, "Дата перевода должна быть позже предыдущего зачисления.");
            var end = open.SchoolClass.AcademicYear.End < f.Start ? open.SchoolClass.AcademicYear.End.AddDays(1) : f.Start;
            Require(!await db.Grades.AnyAsync(x => x.StudentId == f.StudentId && x.SchoolClassId == open.SchoolClassId && x.Date >= end), "После выбранной даты в прежнем классе есть оценки.");
            open.End = end; open.LeavingReason = $"Перевод в {c.Name}, приказ {f.OrderNumber}";
            await db.SaveChangesAsync();
        }
        Require(!await db.Enrollments.AnyAsync(x => x.StudentId == f.StudentId && (x.End == null || x.End > f.Start) && x.Start <= c.AcademicYear.End), "Зачисление пересекается с историей обучения ученика.");
        var others = await db.Enrollments.Where(x => x.SchoolClassId == c.Id && (x.End == null || x.End > f.Start)).ToListAsync();
        var dates = others.Select(x => x.Start).Where(x => x >= f.Start).Append(f.Start).Distinct();
        Require(dates.All(d => others.Count(x => x.Start <= d && (x.End == null || x.End > d)) < c.Capacity), "В классе нет свободных мест.");
        db.Enrollments.Add(new() { StudentId = f.StudentId, SchoolClassId = c.Id, Start = f.Start, OrderNumber = f.OrderNumber.Trim() });
        Audit(actor, $"Зачисление ученика #{f.StudentId} в {c.Name} с {f.Start:dd.MM.yyyy}");
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task Withdraw(int id, DateOnly end, string reason, int actor)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var e = await db.Enrollments.Include(x => x.SchoolClass).ThenInclude(x => x.AcademicYear).SingleOrDefaultAsync(x => x.Id == id) ?? throw new RuleException("Зачисление не найдено.");
        Require(e.End == null, "Зачисление уже закрыто.");
        Require(end > e.Start && end <= Today && end <= e.SchoolClass.AcademicYear.End.AddDays(1), "Некорректная дата выбытия: она должна быть позже зачисления, не позже сегодняшней даты и окончания учебного года + 1 день.");
        Require(!string.IsNullOrWhiteSpace(reason) && reason.Length <= 300, "Укажите основание выбытия (до 300 символов).");
        Require(!await db.Grades.AnyAsync(x => x.StudentId == e.StudentId && x.SchoolClassId == e.SchoolClassId && x.Date >= end), "На дату выбытия или позже есть оценки. Сначала исправьте дату или оценки.");
        e.End = end; e.LeavingReason = reason.Trim(); Audit(actor, $"Закрыто зачисление #{id}: {reason}");
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task SaveSubject(SubjectForm f, int actor)
    {
        Require(!await db.Subjects.AnyAsync(x => x.Id != f.Id && x.Name == f.Name.Trim()), "Предмет с таким названием уже есть.");
        var s = f.Id == 0 ? new Subject() : await db.Subjects.FindAsync(f.Id) ?? throw new RuleException("Предмет не найден.");
        s.Name = f.Name.Trim(); s.ShortName = f.ShortName.Trim(); s.IsActive = f.IsActive;
        if (f.Id == 0) db.Subjects.Add(s);
        Audit(actor, $"Сохранение предмета {s.Name}"); await db.SaveChangesAsync();
    }

    public async Task SaveLesson(LessonForm f, int actor)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var c = await EditableClass(f.SchoolClassId);
        Require(await db.Users.AnyAsync(x => x.Id == f.TeacherId && x.Role == Roles.Teacher && x.IsActive), "Выберите действующего учителя.");
        Require(await db.Subjects.AnyAsync(x => x.Id == f.SubjectId && x.IsActive), "Выберите действующий предмет.");
        Require(f.Day is >= 1 and <= 6 && f.Number is >= 1 and <= 10, "Некорректный день или номер урока.");
        var room = f.Room.Trim().ToUpperInvariant();
        Require(room.Length is > 0 and <= 20, "Укажите кабинет.");
        var conflicts = await db.Lessons.Include(x => x.SchoolClass).Where(x => x.Id != f.Id && x.SchoolClass.AcademicYearId == c.AcademicYearId && x.Day == f.Day && x.Number == f.Number).ToListAsync();
        Require(!conflicts.Any(x => x.SchoolClassId == c.Id), "У класса уже есть урок в это время.");
        Require(!conflicts.Any(x => x.TeacherId == f.TeacherId), "Учитель занят в другом классе.");
        Require(!conflicts.Any(x => x.Room.ToUpperInvariant() == room), "Кабинет занят.");
        var l = f.Id == 0 ? new Lesson() : await db.Lessons.FindAsync(f.Id) ?? throw new RuleException("Урок не найден.");
        if (f.Id != 0) await EditableClass(l.SchoolClassId);
        l.SchoolClassId = f.SchoolClassId; l.SubjectId = f.SubjectId; l.TeacherId = f.TeacherId; l.Day = f.Day; l.Number = f.Number; l.Room = room;
        if (f.Id == 0) db.Lessons.Add(l);
        Audit(actor, $"Сохранение урока: {c.Name}, {Days[f.Day]}, №{f.Number}"); await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task DeleteLesson(int id, int actor)
    {
        var l = await db.Lessons.FindAsync(id) ?? throw new RuleException("Урок не найден.");
        await EditableClass(l.SchoolClassId);
        db.Lessons.Remove(l); Audit(actor, $"Удалён урок #{id}"); await db.SaveChangesAsync();
    }

    public async Task SaveGrade(GradeForm f, int teacher)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var c = await EditableClass(f.SchoolClassId);
        Require(await db.Lessons.AnyAsync(x => x.TeacherId == teacher && x.SchoolClassId == f.SchoolClassId && x.SubjectId == f.SubjectId), "Нет права выставлять оценки в этом классе по этому предмету.");
        Require(f.Value is >= 2 and <= 5, "Допустимы оценки от 2 до 5.");
        Require(f.Date <= Today && f.Date >= c.AcademicYear.Start && f.Date <= c.AcademicYear.End, "Дата должна входить в учебный год и не быть в будущем.");
        Require(WorkTypes.Contains(f.WorkType), "Неизвестный вид работы.");
        Require(await db.Enrollments.AnyAsync(x => x.StudentId == f.StudentId && x.SchoolClassId == f.SchoolClassId && x.Start <= f.Date && (x.End == null || x.End > f.Date)), "На выбранную дату ученик не состоял в классе.");
        var g = f.Id == 0 ? new Grade() : await db.Grades.FindAsync(f.Id) ?? throw new RuleException("Оценка не найдена.");
        if (f.Id != 0)
        {
            Require(g.TeacherId == teacher && g.SchoolClassId == f.SchoolClassId && g.SubjectId == f.SubjectId && g.StudentId == f.StudentId, "Можно исправлять только свои оценки без смены ученика, класса и предмета.");
            Require(g.Version == f.Version, "Оценка уже изменена. Обновите страницу.");
        }
        g.StudentId = f.StudentId; g.SchoolClassId = f.SchoolClassId; g.SubjectId = f.SubjectId; g.TeacherId = teacher;
        g.Date = f.Date; g.Value = f.Value; g.WorkType = f.WorkType; g.Comment = f.Comment?.Trim(); g.ModifiedUtc = DateTime.UtcNow; g.Version = Guid.NewGuid();
        if (f.Id == 0) db.Grades.Add(g);
        Audit(teacher, $"{(f.Id == 0 ? "Выставлена" : "Исправлена")} оценка {g.Value}: ученик #{g.StudentId}, {g.Date:dd.MM.yyyy}");
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task SaveHomework(HomeworkForm f, int teacher)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var c = await EditableClass(f.SchoolClassId);
        Require(await db.Lessons.AnyAsync(x => x.SchoolClassId == c.Id && x.SubjectId == f.SubjectId && x.TeacherId == teacher), "Вы не преподаёте этот предмет в выбранном классе.");
        Require(f.AssignedDate >= c.AcademicYear.Start && f.AssignedDate <= c.AcademicYear.End && f.AssignedDate <= Today, "Дата выдачи должна входить в учебный год и не быть в будущем.");
        Require(f.DueDate >= f.AssignedDate && f.DueDate <= c.AcademicYear.End, "Срок сдачи должен быть не раньше выдачи и входить в учебный год.");
        Require(!string.IsNullOrWhiteSpace(f.Text) && f.Text.Length <= 4000, "Введите задание длиной от 1 до 4000 символов.");
        var h = f.Id == 0 ? new Homework() : await db.Homework.FindAsync(f.Id) ?? throw new RuleException("Задание не найдено.");
        if (f.Id != 0)
        {
            Require(h.TeacherId == teacher && h.SchoolClassId == f.SchoolClassId && h.SubjectId == f.SubjectId, "Можно изменять только свои задания без смены класса и предмета.");
            Require(h.Version == f.Version, "Задание уже изменено. Обновите страницу.");
        }
        h.SchoolClassId = f.SchoolClassId; h.SubjectId = f.SubjectId; h.TeacherId = teacher;
        h.AssignedDate = f.AssignedDate; h.DueDate = f.DueDate; h.Text = f.Text.Trim(); h.Version = Guid.NewGuid();
        if (f.Id == 0) db.Homework.Add(h);
        Audit(teacher, $"Сохранено ДЗ: {c.Name}, предмет #{f.SubjectId}, срок {f.DueDate:dd.MM.yyyy}");
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task DeleteHomework(int id, Guid version, int teacher)
    {
        var h = await db.Homework.FindAsync(id) ?? throw new RuleException("Задание не найдено.");
        Require(h.TeacherId == teacher, "Можно удалять только свои задания.");
        await EditableClass(h.SchoolClassId);
        Require(h.Version == version, "Задание уже изменено. Обновите страницу.");
        Require(await db.Lessons.AnyAsync(x => x.SchoolClassId == h.SchoolClassId && x.SubjectId == h.SubjectId && x.TeacherId == teacher), "Нет доступа к этому классу и предмету.");
        db.Homework.Remove(h); Audit(teacher, $"Удалено ДЗ #{id}"); await db.SaveChangesAsync();
    }

    public async Task DeleteGrade(int id, Guid version, int teacher)
    {
        var g = await db.Grades.FindAsync(id) ?? throw new RuleException("Оценка не найдена.");
        Require(g.TeacherId == teacher, "Можно удалять только свои оценки.");
        await EditableClass(g.SchoolClassId);
        Require(g.Version == version, "Оценка уже изменена. Обновите страницу.");
        Require(await db.Lessons.AnyAsync(x => x.TeacherId == teacher && x.SchoolClassId == g.SchoolClassId && x.SubjectId == g.SubjectId), "Нет доступа к этому журналу.");
        db.Grades.Remove(g); Audit(teacher, $"Удалена оценка #{id}, значение {g.Value}, ученик #{g.StudentId}"); await db.SaveChangesAsync();
    }
}
