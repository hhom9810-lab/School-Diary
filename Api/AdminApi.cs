using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SchoolDiary.Web.Data;
using SchoolDiary.Web.Services;

namespace SchoolDiary.Web.Api;

public record UserRequest(string Login, string? Password, string Role, string FullName, string? Phone, bool IsActive, int? ClassId, DateOnly? BirthDate, int[]? SubjectIds, int[]? ChildIds);
public record SubjectRequest(string NameRu, string NameTg, int MinGrade, int MaxGrade);
public record ClassRequest(int Grade, string Letter, string? Room, int? HomeroomTeacherId);
public record CourseRequest(int ClassId, int SubjectId, int TeacherId, int HoursPerWeek);
public record SlotRequest(int CourseId, int Day, int Number, string? Room);

public static class AdminApi
{
    private static IResult Ok() => Results.Ok(new { ok = true });

    private static string? Check(UserRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.FullName)) return "required";
        if (!Regex.IsMatch(r.Login?.Trim().ToLowerInvariant() ?? "", "^[a-z0-9._-]{3,32}$")) return "bad_login_format";
        if (!Roles.All.Contains(r.Role)) return "bad_request";
        if (r.Role == Roles.Student && r.ClassId is null) return "class_required";
        if (!string.IsNullOrEmpty(r.Password) && r.Password.Length < 6) return "short_password";
        return null;
    }

    // Сохраняет связанные с ролью данные: класс ученика, предметы учителя, детей родителя
    private static async Task<string?> SaveLinks(DiaryDb db, User u, UserRequest r)
    {
        if (u.Role == Roles.Student)
        {
            if (!await db.Classes.AnyAsync(c => c.Id == r.ClassId)) return "not_found";
            var s = await db.Students.FirstOrDefaultAsync(x => x.UserId == u.Id);
            if (s == null) db.Students.Add(s = new Student { UserId = u.Id, BirthDate = new DateOnly(2012, 1, 1) });
            s.SchoolClassId = r.ClassId!.Value;
            if (r.BirthDate is DateOnly b) s.BirthDate = b;
        }
        if (u.Role == Roles.Teacher && r.SubjectIds != null)
        {
            db.TeacherSubjects.RemoveRange(await db.TeacherSubjects.Where(x => x.TeacherId == u.Id).ToListAsync());
            db.TeacherSubjects.AddRange(r.SubjectIds.Distinct().Select(id => new TeacherSubject { TeacherId = u.Id, SubjectId = id }));
        }
        if (u.Role == Roles.Parent && r.ChildIds != null)
        {
            var ids = r.ChildIds.Distinct().ToList();
            if (await db.Students.CountAsync(s => ids.Contains(s.Id)) != ids.Count) return "not_found";
            db.ParentLinks.RemoveRange(await db.ParentLinks.Where(x => x.ParentId == u.Id).ToListAsync());
            db.ParentLinks.AddRange(ids.Select(id => new ParentLink { ParentId = u.Id, StudentId = id }));
        }
        return null;
    }

    public static void MapAdmin(this IEndpointRouteBuilder app)
    {
        var g = app.ForRoles("/admin", Roles.Admin);

        g.MapGet("/users", async (string? role, string? search, int? classId, int? page, DiaryDb db) =>
        {
            var users = await db.Users.Where(u => role == null || role == "" || u.Role == role).ToListAsync();
            var students = await db.Students.Include(s => s.SchoolClass).ToDictionaryAsync(s => s.UserId);
            // Поиск выполняется в памяти: SQLite не умеет сравнивать кириллицу без учёта регистра
            var filtered = users.Where(u => string.IsNullOrWhiteSpace(search)
                    || u.FullName.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase)
                    || u.Login.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
                .Where(u => classId == null || (students.TryGetValue(u.Id, out var s) && s.SchoolClassId == classId))
                .OrderBy(u => u.Role).ThenBy(u => u.FullName).ToList();
            int current = Math.Max(1, page ?? 1);
            return Results.Ok(new
            {
                total = filtered.Count, page = current, pageSize = 25,
                items = filtered.Skip((current - 1) * 25).Take(25).Select(u =>
                {
                    students.TryGetValue(u.Id, out var s);
                    return new { u.Id, u.Login, u.Role, u.FullName, u.Phone, u.IsActive, studentId = s?.Id, classId = s?.SchoolClassId, birthDate = s?.BirthDate, className = s == null ? null : $"{s.SchoolClass!.Grade}{s.SchoolClass.Letter}" };
                })
            });
        });

        g.MapGet("/users/{id:int}/links", async (int id, DiaryDb db) =>
        {
            var children = await db.ParentLinks.Where(l => l.ParentId == id).Select(l => l.StudentId).ToListAsync();
            return new
            {
                subjectIds = await db.TeacherSubjects.Where(t => t.TeacherId == id).Select(t => t.SubjectId).ToListAsync(),
                childIds = children
            };
        });

        g.MapGet("/students", async (DiaryDb db) =>
            (await db.Students.Include(s => s.User).Include(s => s.SchoolClass).ToListAsync())
                .OrderBy(s => s.User!.FullName).Select(s => new { s.Id, name = $"{s.User!.FullName} ({s.SchoolClass!.Grade}{s.SchoolClass.Letter})" }));

        g.MapGet("/teachers", async (DiaryDb db) =>
        {
            var links = await db.TeacherSubjects.ToListAsync();
            var teachers = await db.Users.Where(u => u.Role == Roles.Teacher && u.IsActive).OrderBy(u => u.FullName).ToListAsync();
            return teachers.Select(t => new { t.Id, t.FullName, subjectIds = links.Where(l => l.TeacherId == t.Id).Select(l => l.SubjectId) });
        });

        g.MapPost("/users", async (UserRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (Check(r) is string error) return Helpers.Error(error);
            if (string.IsNullOrEmpty(r.Password)) return Helpers.Error("short_password");
            string login = r.Login.Trim().ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.Login == login)) return Helpers.Error("login_taken");
            if (r.Role == Roles.Student && !await db.Classes.AnyAsync(c => c.Id == r.ClassId)) return Helpers.Error("not_found", 404);
            var user = new User { Login = login, Role = r.Role, FullName = r.FullName.Trim(), Phone = r.Phone?.Trim() ?? "", IsActive = r.IsActive, PasswordHash = Passwords.Hash(r.Password) };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            if (await SaveLinks(db, user, r) is string linkError) return Helpers.Error(linkError);
            db.Log(p, "user_add", login);
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapPut("/users/{id:int}", async (int id, UserRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
            if (user is null) return Helpers.Error("not_found", 404);
            if (Check(r) is string error) return Helpers.Error(error);
            string login = r.Login.Trim().ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.Login == login && u.Id != id)) return Helpers.Error("login_taken");
            // Роль не меняется: с ней связаны оценки, нагрузка и т. п.
            if (r.Role != user.Role) return Helpers.Error("role_locked");
            if (id == p.UserId() && !r.IsActive) return Helpers.Error("self_block");
            user.Login = login; user.FullName = r.FullName.Trim(); user.Phone = r.Phone?.Trim() ?? ""; user.IsActive = r.IsActive;
            bool reset = !string.IsNullOrEmpty(r.Password);
            if (reset && id == p.UserId()) return Helpers.Error("use_profile");
            if (reset) user.PasswordHash = Passwords.Hash(r.Password!);
            if (await SaveLinks(db, user, r) is string linkError) return Helpers.Error(linkError);
            db.Log(p, reset ? "user_edit_password" : "user_edit", login);
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapPost("/subjects", async (SubjectRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (string.IsNullOrWhiteSpace(r.NameRu) || string.IsNullOrWhiteSpace(r.NameTg)) return Helpers.Error("required");
            if (r.MinGrade < 1 || r.MaxGrade > 11 || r.MinGrade > r.MaxGrade) return Helpers.Error("bad_request");
            db.Subjects.Add(new Subject { NameRu = r.NameRu.Trim(), NameTg = r.NameTg.Trim(), MinGrade = r.MinGrade, MaxGrade = r.MaxGrade });
            db.Log(p, "subject_add", r.NameRu);
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapPut("/subjects/{id:int}", async (int id, SubjectRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await db.Subjects.FirstOrDefaultAsync(x => x.Id == id);
            if (s is null) return Helpers.Error("not_found", 404);
            if (string.IsNullOrWhiteSpace(r.NameRu) || string.IsNullOrWhiteSpace(r.NameTg)) return Helpers.Error("required");
            if (r.MinGrade < 1 || r.MaxGrade > 11 || r.MinGrade > r.MaxGrade) return Helpers.Error("bad_request");
            s.NameRu = r.NameRu.Trim(); s.NameTg = r.NameTg.Trim(); s.MinGrade = r.MinGrade; s.MaxGrade = r.MaxGrade;
            db.Log(p, "subject_edit", s.NameRu);
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapDelete("/subjects/{id:int}", async (int id, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await db.Subjects.FirstOrDefaultAsync(x => x.Id == id);
            if (s is null) return Helpers.Error("not_found", 404);
            if (await db.Courses.AnyAsync(c => c.SubjectId == id)) return Helpers.Error("in_use");
            db.TeacherSubjects.RemoveRange(await db.TeacherSubjects.Where(t => t.SubjectId == id).ToListAsync());
            db.Subjects.Remove(s);
            db.Log(p, "subject_delete", s.NameRu);
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapPost("/classes", async (ClassRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            string letter = (r.Letter ?? "").Trim().ToUpperInvariant();
            if (r.Grade is < 1 or > 11 || letter.Length is < 1 or > 2) return Helpers.Error("bad_request");
            if (await db.Classes.AnyAsync(c => c.Grade == r.Grade && c.Letter == letter)) return Helpers.Error("exists");
            db.Classes.Add(new SchoolClass { Grade = r.Grade, Letter = letter, Room = r.Room?.Trim() ?? "", HomeroomTeacherId = r.HomeroomTeacherId });
            db.Log(p, "class_add", $"{r.Grade}{letter}");
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapPut("/classes/{id:int}", async (int id, ClassRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            var c = await db.Classes.FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return Helpers.Error("not_found", 404);
            string letter = (r.Letter ?? "").Trim().ToUpperInvariant();
            if (r.Grade is < 1 or > 11 || letter.Length is < 1 or > 2) return Helpers.Error("bad_request");
            if (await db.Classes.AnyAsync(x => x.Id != id && x.Grade == r.Grade && x.Letter == letter)) return Helpers.Error("exists");
            c.Grade = r.Grade; c.Letter = letter; c.Room = r.Room?.Trim() ?? ""; c.HomeroomTeacherId = r.HomeroomTeacherId;
            db.Log(p, "class_edit", $"{r.Grade}{letter}");
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapDelete("/classes/{id:int}", async (int id, DiaryDb db, ClaimsPrincipal p) =>
        {
            var c = await db.Classes.FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return Helpers.Error("not_found", 404);
            if (await db.Students.AnyAsync(s => s.SchoolClassId == id) || await db.Courses.AnyAsync(s => s.SchoolClassId == id)) return Helpers.Error("in_use");
            db.Classes.Remove(c);
            db.Log(p, "class_delete", $"{c.Grade}{c.Letter}");
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapPost("/courses", async (CourseRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (r.HoursPerWeek is < 1 or > 10) return Helpers.Error("bad_request");
            if (!await db.Classes.AnyAsync(c => c.Id == r.ClassId) || !await db.Subjects.AnyAsync(s => s.Id == r.SubjectId)
                || !await db.Users.AnyAsync(u => u.Id == r.TeacherId && u.Role == Roles.Teacher)) return Helpers.Error("not_found", 404);
            var course = await db.Courses.FirstOrDefaultAsync(c => c.SchoolClassId == r.ClassId && c.SubjectId == r.SubjectId);
            if (course != null)
            {
                // Смена учителя: проверяем, свободен ли он в часы этого курса
                var other = await db.Courses.Where(c => c.TeacherId == r.TeacherId && c.Id != course.Id).Select(c => c.Id).ToListAsync();
                var mine = await db.Schedule.Where(s => s.CourseId == course.Id).ToListAsync();
                var busy = await db.Schedule.Where(s => other.Contains(s.CourseId)).ToListAsync();
                if (mine.Any(a => busy.Any(b => a.Day == b.Day && a.Number == b.Number))) return Helpers.Error("teacher_busy");
                course.TeacherId = r.TeacherId; course.HoursPerWeek = r.HoursPerWeek;
            }
            else db.Courses.Add(new Course { SchoolClassId = r.ClassId, SubjectId = r.SubjectId, TeacherId = r.TeacherId, HoursPerWeek = r.HoursPerWeek });
            db.Log(p, "course_save", $"class={r.ClassId} subject={r.SubjectId} teacher={r.TeacherId}");
            await db.SaveChangesAsync();
            return Ok();
        });

        // Постановка урока в расписание с проверкой накладок
        g.MapPost("/schedule", async (SlotRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (r.Day is < 1 or > 6 || r.Number is < 1 or > 7) return Helpers.Error("bad_request");
            var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == r.CourseId);
            if (course is null) return Helpers.Error("not_found", 404);
            var related = await db.Courses.Where(c => c.SchoolClassId == course.SchoolClassId || c.TeacherId == course.TeacherId).ToListAsync();
            var ids = related.Select(c => c.Id).ToList();
            var same = await db.Schedule.Where(s => s.Day == r.Day && s.Number == r.Number && ids.Contains(s.CourseId)).ToListAsync();
            foreach (var s in same)
            {
                var c = related.First(x => x.Id == s.CourseId);
                if (c.SchoolClassId == course.SchoolClassId) return Helpers.Error("class_busy");
                return Helpers.Error("teacher_busy");
            }
            string room = r.Room?.Trim() ?? "";
            if (room != "" && await db.Schedule.AnyAsync(s => s.Day == r.Day && s.Number == r.Number && s.Room == room)) return Helpers.Error("room_busy");
            db.Schedule.Add(new ScheduleSlot { CourseId = r.CourseId, Day = r.Day, Number = r.Number, Room = room });
            db.Log(p, "schedule_add", $"course={r.CourseId} {r.Day}/{r.Number}");
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapDelete("/schedule/{id:int}", async (int id, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await db.Schedule.FirstOrDefaultAsync(x => x.Id == id);
            if (s is null) return Helpers.Error("not_found", 404);
            db.Schedule.Remove(s);
            db.Log(p, "schedule_delete", $"course={s.CourseId} {s.Day}/{s.Number}");
            await db.SaveChangesAsync();
            return Ok();
        });

        g.MapGet("/audit", async (DiaryDb db) =>
        {
            var list = await db.Audit.OrderByDescending(a => a.Id).Take(200).ToListAsync();
            var ids = list.Select(a => a.UserId).Distinct().ToList();
            var names = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
            return list.Select(a => new { a.Id, a.At, a.Action, a.Details, user = names.GetValueOrDefault(a.UserId, "") });
        });
    }
}
