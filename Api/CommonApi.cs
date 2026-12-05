using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SchoolDiary.Web.Data;
using SchoolDiary.Web.Services;

namespace SchoolDiary.Web.Api;

public record AnnouncementRequest(string Title, string Body, string Audience, int? ClassId);
public record MessageRequest(int ToId, string Text);

public static class CommonApi
{
    // Классы, к которым пользователь имеет отношение
    private static async Task<List<int>> OwnClassIds(DiaryDb db, ClaimsPrincipal p)
    {
        int id = p.UserId();
        switch (p.Role())
        {
            case Roles.Student:
                return await db.Students.Where(s => s.UserId == id).Select(s => s.SchoolClassId).ToListAsync();
            case Roles.Parent:
                var children = await db.ParentLinks.Where(l => l.ParentId == id).Select(l => l.StudentId).ToListAsync();
                return await db.Students.Where(s => children.Contains(s.Id)).Select(s => s.SchoolClassId).ToListAsync();
            case Roles.Teacher:
                var taught = await db.Courses.Where(c => c.TeacherId == id).Select(c => c.SchoolClassId).ToListAsync();
                var own = await db.Classes.Where(c => c.HomeroomTeacherId == id).Select(c => c.Id).ToListAsync();
                return taught.Concat(own).Distinct().ToList();
            default:
                return await db.Classes.Select(c => c.Id).ToListAsync();
        }
    }

    // Кому пользователь может писать: связь «учитель — ученик/родитель», плюс администрация
    private static async Task<List<User>> Contacts(DiaryDb db, ClaimsPrincipal p)
    {
        int id = p.UserId();
        string role = p.Role();
        var users = await db.Users.Where(u => u.IsActive && u.Id != id).ToListAsync();
        if (role is Roles.Admin or Roles.Director) return users;

        var classIds = await OwnClassIds(db, p);
        var allowed = new HashSet<int>(users.Where(u => u.Role is Roles.Admin or Roles.Director).Select(u => u.Id));
        if (role == Roles.Teacher)
        {
            foreach (var u in users.Where(u => u.Role == Roles.Teacher)) allowed.Add(u.Id);
            var pupils = await db.Students.Where(s => classIds.Contains(s.SchoolClassId)).ToListAsync();
            var pupilIds = pupils.Select(s => s.Id).ToList();
            foreach (var s in pupils) allowed.Add(s.UserId);
            foreach (var l in await db.ParentLinks.Where(l => pupilIds.Contains(l.StudentId)).ToListAsync()) allowed.Add(l.ParentId);
        }
        else
        {
            foreach (var c in await db.Courses.Where(c => classIds.Contains(c.SchoolClassId)).ToListAsync()) allowed.Add(c.TeacherId);
            foreach (var c in await db.Classes.Where(c => classIds.Contains(c.Id)).ToListAsync())
                if (c.HomeroomTeacherId is int t) allowed.Add(t);
        }
        return users.Where(u => allowed.Contains(u.Id)).ToList();
    }

    public static void MapCommon(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("");
        g.RequireAuthorization();

        g.MapGet("/me", async (DiaryDb db, ClaimsPrincipal p) =>
        {
            int id = p.UserId();
            var u = await db.Users.FirstAsync(x => x.Id == id);
            var classes = await db.Classes.ToListAsync();
            var childIds = u.Role == Roles.Parent
                ? await db.ParentLinks.Where(l => l.ParentId == id).Select(l => l.StudentId).ToListAsync()
                : new List<int>();
            var students = await db.Students.Include(s => s.User).Where(s => s.UserId == id || childIds.Contains(s.Id)).ToListAsync();
            int unread = await db.Messages.CountAsync(m => m.ToId == id && !m.IsRead);
            var today = SchoolCalendar.Today;
            return Results.Ok(new
            {
                u.Id, u.Login, u.FullName, u.Role, u.Phone, unread,
                today = today.ToString("yyyy-MM-dd"),
                quarter = SchoolCalendar.CurrentQuarter(today),
                students = students.Select(s =>
                {
                    var c = classes.First(x => x.Id == s.SchoolClassId);
                    return new { s.Id, s.User!.FullName, className = $"{c.Grade}{c.Letter}" };
                }),
                homeroom = classes.Where(c => c.HomeroomTeacherId == id).Select(Helpers.ClassDto),
            });
        });

        g.MapGet("/subjects", async (DiaryDb db) => (await db.Subjects.OrderBy(s => s.Id).ToListAsync()).Select(Helpers.SubjectDto));

        g.MapGet("/classes", async (DiaryDb db) =>
        {
            var classes = await db.Classes.OrderBy(c => c.Grade).ThenBy(c => c.Letter).ToListAsync();
            var names = await db.Users.Where(u => u.Role == Roles.Teacher).ToDictionaryAsync(u => u.Id, u => u.FullName);
            var students = await db.Students.ToListAsync();
            return classes.Select(c => new
            {
                c.Id, c.Grade, c.Letter, name = $"{c.Grade}{c.Letter}", c.Room, c.HomeroomTeacherId,
                homeroom = c.HomeroomTeacherId is int t ? names.GetValueOrDefault(t) : null,
                students = students.Count(s => s.SchoolClassId == c.Id)
            });
        });

        // Расписание класса или учителя
        g.MapGet("/schedule", async (int? classId, int? teacherId, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (p.Role() is Roles.Student or Roles.Parent)
            {
                var own = await OwnClassIds(db, p);
                if (classId is null || !own.Contains(classId.Value)) return Helpers.Error("forbidden", 403);
                teacherId = null;
            }
            if (classId is null && teacherId is null) return Helpers.Error("bad_request");
            var courses = await db.Courses.Include(c => c.Subject).Include(c => c.Teacher).Include(c => c.SchoolClass)
                .Where(c => (classId == null || c.SchoolClassId == classId) && (teacherId == null || c.TeacherId == teacherId)).ToListAsync();
            var ids = courses.Select(c => c.Id).ToList();
            var slots = await db.Schedule.Where(s => ids.Contains(s.CourseId)).ToListAsync();
            var map = courses.ToDictionary(c => c.Id);
            return Results.Ok(slots.OrderBy(s => s.Day).ThenBy(s => s.Number).Select(s => new
            {
                s.Id, s.Day, s.Number, s.Room, s.CourseId,
                subject = Helpers.SubjectDto(map[s.CourseId].Subject!),
                teacher = map[s.CourseId].Teacher!.FullName,
                className = $"{map[s.CourseId].SchoolClass!.Grade}{map[s.CourseId].SchoolClass!.Letter}"
            }));
        });

        g.MapGet("/announcements", async (DiaryDb db, ClaimsPrincipal p) =>
        {
            int id = p.UserId();
            string role = p.Role();
            var classIds = await OwnClassIds(db, p);
            var all = await db.Announcements.OrderByDescending(a => a.CreatedAt).ToListAsync();
            var visible = all.Where(a => role is Roles.Admin or Roles.Director || a.AuthorId == id || a.Audience == "all"
                || a.Audience == role + "s" || (a.Audience == "class" && a.SchoolClassId is int c && classIds.Contains(c))).Take(100).ToList();
            var authorIds = visible.Select(a => a.AuthorId).ToList();
            var authors = await db.Users.Where(u => authorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
            var classes = await db.Classes.ToListAsync();
            return visible.Select(a => new
            {
                a.Id, a.Title, a.Body, a.Audience, a.CreatedAt, author = authors.GetValueOrDefault(a.AuthorId, ""),
                className = classes.Where(c => c.Id == a.SchoolClassId).Select(c => $"{c.Grade}{c.Letter}").FirstOrDefault(),
                canDelete = a.AuthorId == id || role == Roles.Admin
            });
        });

        g.MapPost("/announcements", async (AnnouncementRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            string role = p.Role();
            if (role is Roles.Student or Roles.Parent) return Helpers.Error("forbidden", 403);
            if (string.IsNullOrWhiteSpace(r.Title) || string.IsNullOrWhiteSpace(r.Body)) return Helpers.Error("required");
            if (r.Audience is not ("all" or "teachers" or "students" or "parents" or "class")) return Helpers.Error("bad_request");
            if (r.Audience == "class" && (r.ClassId is null || !(await OwnClassIds(db, p)).Contains(r.ClassId.Value))) return Helpers.Error("forbidden", 403);
            // Учитель пишет только своим классам
            if (role == Roles.Teacher && r.Audience != "class") return Helpers.Error("forbidden", 403);
            db.Announcements.Add(new Announcement { AuthorId = p.UserId(), Title = r.Title.Trim(), Body = r.Body.Trim(), Audience = r.Audience, SchoolClassId = r.Audience == "class" ? r.ClassId : null, CreatedAt = DateTime.Now });
            db.Log(p, "announcement", r.Title);
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapDelete("/announcements/{id:int}", async (int id, DiaryDb db, ClaimsPrincipal p) =>
        {
            var a = await db.Announcements.FirstOrDefaultAsync(x => x.Id == id);
            if (a is null) return Helpers.Error("not_found", 404);
            if (a.AuthorId != p.UserId() && p.Role() != Roles.Admin) return Helpers.Error("forbidden", 403);
            db.Announcements.Remove(a);
            db.Log(p, "announcement_delete", a.Title);
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapGet("/contacts", async (DiaryDb db, ClaimsPrincipal p) =>
            (await Contacts(db, p)).OrderBy(u => u.FullName).Select(u => new { u.Id, u.FullName, u.Role }));

        g.MapGet("/messages", async (DiaryDb db, ClaimsPrincipal p) =>
        {
            int id = p.UserId();
            var list = await db.Messages.Where(m => m.FromId == id || m.ToId == id).OrderByDescending(m => m.SentAt).ToListAsync();
            var ids = list.SelectMany(m => new[] { m.FromId, m.ToId }).Distinct().ToList();
            var names = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
            var result = list.Select(m => new { m.Id, m.Text, m.SentAt, incoming = m.ToId == id, unread = m.ToId == id && !m.IsRead, otherId = m.ToId == id ? m.FromId : m.ToId, other = names.GetValueOrDefault(m.ToId == id ? m.FromId : m.ToId, "") }).ToList();
            foreach (var m in list.Where(m => m.ToId == id && !m.IsRead)) m.IsRead = true;
            await db.SaveChangesAsync();
            return result;
        });

        g.MapPost("/messages", async (MessageRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (string.IsNullOrWhiteSpace(r.Text) || r.Text.Length > 2000) return Helpers.Error("required");
            if (!(await Contacts(db, p)).Any(u => u.Id == r.ToId)) return Helpers.Error("forbidden", 403);
            db.Messages.Add(new Message { FromId = p.UserId(), ToId = r.ToId, Text = r.Text.Trim(), SentAt = DateTime.Now });
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });
    }
}
