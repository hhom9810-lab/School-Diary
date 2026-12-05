using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SchoolDiary.Web.Data;
using SchoolDiary.Web.Services;

namespace SchoolDiary.Web.Api;

public record DoneRequest(bool Done);

public static class StudentApi
{
    // Ученик видит только себя, родитель — только своих детей
    private static async Task<Student?> Find(DiaryDb db, ClaimsPrincipal p, int studentId)
    {
        int uid = p.UserId();
        var s = await db.Students.Include(x => x.User).Include(x => x.SchoolClass).FirstOrDefaultAsync(x => x.Id == studentId);
        if (s is null) return null;
        if (p.Role() == Roles.Student) return s.UserId == uid ? s : null;
        return await db.ParentLinks.AnyAsync(l => l.ParentId == uid && l.StudentId == studentId) ? s : null;
    }

    public static void MapStudent(this IEndpointRouteBuilder app)
    {
        var g = app.ForRoles("/student/{studentId:int}", Roles.Student, Roles.Parent);

        g.MapGet("/overview", async (int studentId, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await Find(db, p, studentId);
            if (s is null) return Helpers.Error("forbidden", 403);
            var today = SchoolCalendar.Today;
            int q = SchoolCalendar.CurrentQuarter(today);
            var scores = await DiaryQueries.Scores(db, q, s.SchoolClassId);
            var mine = scores.First(x => x.Id == s.Id);
            var courses = await db.Courses.Include(c => c.Subject).Where(c => c.SchoolClassId == s.SchoolClassId).ToListAsync();
            var map = courses.ToDictionary(c => c.Id);
            var recent = await db.Marks.Where(m => m.StudentId == s.Id).OrderByDescending(m => m.Date).ThenByDescending(m => m.Id).Take(8).ToListAsync();
            var ids = courses.Select(c => c.Id).ToList();
            int day = SchoolCalendar.DayNumber(today);
            var slots = await db.Schedule.Where(x => x.Day == day && ids.Contains(x.CourseId)).OrderBy(x => x.Number).ToListAsync();
            var done = await db.HomeworkDone.Where(d => d.StudentId == s.Id).Select(d => d.HomeworkId).ToListAsync();
            var pending = await db.Homeworks.CountAsync(h => ids.Contains(h.CourseId) && h.DueDate >= today && !done.Contains(h.Id));
            return Results.Ok(new
            {
                s.User!.FullName, className = $"{s.SchoolClass!.Grade}{s.SchoolClass.Letter}", classId = s.SchoolClassId,
                average = mine.Average, absences = mine.Absences, rank = mine.Average == null ? (int?)null : scores.IndexOf(mine) + 1, classSize = scores.Count, pending,
                recent = recent.Select(m => new { m.Value, m.Type, m.Date, m.Comment, subject = Helpers.SubjectDto(map[m.CourseId].Subject!) }),
                today = slots.Select(x => new { x.Number, x.Room, subject = Helpers.SubjectDto(map[x.CourseId].Subject!) })
            });
        });

        g.MapGet("/marks", async (int studentId, int quarter, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await Find(db, p, studentId);
            if (s is null) return Helpers.Error("forbidden", 403);
            var (from, to) = SchoolCalendar.Quarter(quarter, SchoolCalendar.Today);
            var courses = await db.Courses.Include(c => c.Subject).Where(c => c.SchoolClassId == s.SchoolClassId).ToListAsync();
            var marks = await db.Marks.Where(m => m.StudentId == s.Id && m.Date >= from && m.Date <= to).OrderBy(m => m.Date).ToListAsync();
            return Results.Ok(courses.OrderBy(c => c.SubjectId).Select(c => new
            {
                subject = Helpers.SubjectDto(c.Subject!),
                average = GradeMath.Average(marks.Where(m => m.CourseId == c.Id).Select(m => m.Value)),
                marks = marks.Where(m => m.CourseId == c.Id).Select(m => new { m.Value, m.Type, m.Date, m.Comment })
            }));
        });

        g.MapGet("/homework", async (int studentId, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await Find(db, p, studentId);
            if (s is null) return Helpers.Error("forbidden", 403);
            var courses = await db.Courses.Include(c => c.Subject).Where(c => c.SchoolClassId == s.SchoolClassId).ToListAsync();
            var map = courses.ToDictionary(c => c.Id);
            var ids = courses.Select(c => c.Id).ToList();
            var from = SchoolCalendar.Today.AddDays(-14);
            var list = await db.Homeworks.Where(h => ids.Contains(h.CourseId) && h.DueDate >= from).OrderBy(h => h.DueDate).ToListAsync();
            var done = await db.HomeworkDone.Where(d => d.StudentId == s.Id).Select(d => d.HomeworkId).ToListAsync();
            return Results.Ok(list.Select(h => new { h.Id, h.Text, h.AssignedOn, h.DueDate, done = done.Contains(h.Id), subject = Helpers.SubjectDto(map[h.CourseId].Subject!) }));
        });

        // Отметка «выполнено» — только сам ученик
        g.MapPost("/homework/{homeworkId:int}", async (int studentId, int homeworkId, DoneRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await Find(db, p, studentId);
            if (s is null || p.Role() != Roles.Student) return Helpers.Error("forbidden", 403);
            var h = await db.Homeworks.FirstOrDefaultAsync(x => x.Id == homeworkId);
            if (h is null || !await db.Courses.AnyAsync(c => c.Id == h.CourseId && c.SchoolClassId == s.SchoolClassId)) return Helpers.Error("not_found", 404);
            var row = await db.HomeworkDone.FirstOrDefaultAsync(d => d.HomeworkId == homeworkId && d.StudentId == s.Id);
            if (r.Done && row is null) db.HomeworkDone.Add(new HomeworkDone { HomeworkId = homeworkId, StudentId = s.Id });
            if (!r.Done && row is not null) db.HomeworkDone.Remove(row);
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapGet("/attendance", async (int studentId, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await Find(db, p, studentId);
            if (s is null) return Helpers.Error("forbidden", 403);
            var map = await db.Courses.Include(c => c.Subject).Where(c => c.SchoolClassId == s.SchoolClassId).ToDictionaryAsync(c => c.Id);
            var list = await db.Attendance.Where(a => a.StudentId == s.Id).OrderByDescending(a => a.Date).ToListAsync();
            return Results.Ok(list.Where(a => map.ContainsKey(a.CourseId)).Select(a => new { a.Date, a.Status, subject = Helpers.SubjectDto(map[a.CourseId].Subject!) }));
        });

        g.MapGet("/report", async (int studentId, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await Find(db, p, studentId);
            return s is null ? Helpers.Error("forbidden", 403) : Results.Ok(await DiaryQueries.ReportCard(db, s));
        });
    }
}
