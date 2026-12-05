using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SchoolDiary.Web.Data;
using SchoolDiary.Web.Services;

namespace SchoolDiary.Web.Api;

public record MarkRequest(int StudentId, DateOnly Date, int Value, string Type, string? Comment);
public record AttendanceRequest(int StudentId, DateOnly Date, string Status);
public record TopicRequest(DateOnly Date, string Topic);
public record HomeworkRequest(string Text, DateOnly DueDate);
public record PeriodRequest(int StudentId, int Period, int? Value);

public static class TeacherApi
{
    private static readonly string[] MarkTypes = { "answer", "homework", "test", "control", "project" };

    // write = true: изменять журнал может только учитель этого предмета
    private static async Task<Course?> Find(DiaryDb db, ClaimsPrincipal p, int courseId, bool write)
    {
        var c = await db.Courses.Include(x => x.Subject).Include(x => x.SchoolClass).Include(x => x.Teacher).FirstOrDefaultAsync(x => x.Id == courseId);
        if (c is null) return null;
        if (c.TeacherId == p.UserId() && p.Role() == Roles.Teacher) return c;
        if (write) return null;
        if (p.Role() is Roles.Director or Roles.Admin) return c;
        return c.SchoolClass!.HomeroomTeacherId == p.UserId() ? c : null;
    }

    private static Task<bool> InClass(DiaryDb db, int studentId, Course c) =>
        db.Students.AnyAsync(s => s.Id == studentId && s.SchoolClassId == c.SchoolClassId);

    private static bool BadDate(DateOnly d)
    {
        var today = SchoolCalendar.Today;
        return d > today || d < SchoolCalendar.Quarter(1, today).From;
    }

    public static void MapTeacher(this IEndpointRouteBuilder app)
    {
        var g = app.ForRoles("/journal", Roles.Teacher, Roles.Director, Roles.Admin);

        g.MapGet("/courses", async (int? classId, DiaryDb db, ClaimsPrincipal p) =>
        {
            int uid = p.UserId();
            bool teacher = p.Role() == Roles.Teacher;
            if (!teacher && classId is null) return Helpers.Error("bad_request");
            var list = await db.Courses.Include(c => c.Subject).Include(c => c.SchoolClass).Include(c => c.Teacher)
                .Where(c => (!teacher || c.TeacherId == uid) && (classId == null || c.SchoolClassId == classId)).ToListAsync();
            return Results.Ok(list.OrderBy(c => c.SchoolClass!.Grade).ThenBy(c => c.SchoolClass!.Letter).ThenBy(c => c.SubjectId).Select(c => new
            {
                c.Id, classId = c.SchoolClassId, className = $"{c.SchoolClass!.Grade}{c.SchoolClass.Letter}",
                subject = Helpers.SubjectDto(c.Subject!), teacher = c.Teacher!.FullName, c.HoursPerWeek
            }));
        });

        g.MapGet("/{courseId:int}", async (int courseId, int quarter, DiaryDb db, ClaimsPrincipal p) =>
        {
            var c = await Find(db, p, courseId, false);
            if (c is null) return Helpers.Error("forbidden", 403);
            var today = SchoolCalendar.Today;
            var (from, to) = SchoolCalendar.Quarter(quarter, today);
            var students = await db.Students.Include(s => s.User).Where(s => s.SchoolClassId == c.SchoolClassId).ToListAsync();
            var marks = await db.Marks.Where(m => m.CourseId == courseId && m.Date >= from && m.Date <= to).ToListAsync();
            var attendance = await db.Attendance.Where(a => a.CourseId == courseId && a.Date >= from && a.Date <= to).ToListAsync();
            var finals = await db.PeriodGrades.Where(f => f.CourseId == courseId).ToListAsync();
            var topics = await db.Topics.Where(t => t.CourseId == courseId && t.Date >= from && t.Date <= to).ToListAsync();
            var days = await db.Schedule.Where(s => s.CourseId == courseId).Select(s => s.Day).ToListAsync();

            // Столбцы журнала: дни по расписанию плюс все даты, где уже есть записи
            var dates = new SortedSet<DateOnly>(marks.Select(m => m.Date).Concat(attendance.Select(a => a.Date)).Concat(topics.Select(t => t.Date)));
            for (var d = from; d <= to && d <= today; d = d.AddDays(1))
                if (days.Contains(SchoolCalendar.DayNumber(d))) dates.Add(d);

            return Results.Ok(new
            {
                canEdit = c.TeacherId == p.UserId() && p.Role() == Roles.Teacher,
                subject = Helpers.SubjectDto(c.Subject!), className = $"{c.SchoolClass!.Grade}{c.SchoolClass.Letter}", teacher = c.Teacher!.FullName,
                dates,
                topics = topics.Select(t => new { t.Date, t.Topic }),
                students = students.OrderBy(s => s.User!.FullName).Select(s => new
                {
                    s.Id, s.User!.FullName,
                    average = GradeMath.Average(marks.Where(m => m.StudentId == s.Id).Select(m => m.Value)),
                    final = finals.FirstOrDefault(f => f.StudentId == s.Id && f.Period == quarter)?.Value,
                    year = finals.FirstOrDefault(f => f.StudentId == s.Id && f.Period == 0)?.Value,
                    marks = marks.Where(m => m.StudentId == s.Id).Select(m => new { m.Id, m.Date, m.Value, m.Type, m.Comment }),
                    attendance = attendance.Where(a => a.StudentId == s.Id).Select(a => new { a.Date, a.Status })
                })
            });
        });

        g.MapPost("/{courseId:int}/marks", async (int courseId, MarkRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            var c = await Find(db, p, courseId, true);
            if (c is null || !await InClass(db, r.StudentId, c)) return Helpers.Error("forbidden", 403);
            if (r.Value is < 1 or > 10 || !MarkTypes.Contains(r.Type)) return Helpers.Error("bad_mark");
            if (BadDate(r.Date)) return Helpers.Error("bad_date");
            db.Marks.Add(new Mark { CourseId = courseId, StudentId = r.StudentId, Date = r.Date, Value = r.Value, Type = r.Type, Comment = r.Comment?.Trim() ?? "" });
            db.Log(p, "mark_add", $"course={courseId} student={r.StudentId} {r.Date:yyyy-MM-dd}: {r.Value}");
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapPut("/{courseId:int}/marks/{markId:int}", async (int courseId, int markId, MarkRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (await Find(db, p, courseId, true) is null) return Helpers.Error("forbidden", 403);
            var m = await db.Marks.FirstOrDefaultAsync(x => x.Id == markId && x.CourseId == courseId);
            if (m is null) return Helpers.Error("not_found", 404);
            if (r.Value is < 1 or > 10 || !MarkTypes.Contains(r.Type)) return Helpers.Error("bad_mark");
            db.Log(p, "mark_edit", $"mark={markId}: {m.Value} -> {r.Value}");
            m.Value = r.Value; m.Type = r.Type; m.Comment = r.Comment?.Trim() ?? "";
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapDelete("/{courseId:int}/marks/{markId:int}", async (int courseId, int markId, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (await Find(db, p, courseId, true) is null) return Helpers.Error("forbidden", 403);
            var m = await db.Marks.FirstOrDefaultAsync(x => x.Id == markId && x.CourseId == courseId);
            if (m is null) return Helpers.Error("not_found", 404);
            db.Marks.Remove(m);
            db.Log(p, "mark_delete", $"course={courseId} student={m.StudentId} {m.Date:yyyy-MM-dd}: {m.Value}");
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        // Посещаемость: статус "present" убирает запись об отсутствии
        g.MapPost("/{courseId:int}/attendance", async (int courseId, AttendanceRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            var c = await Find(db, p, courseId, true);
            if (c is null || !await InClass(db, r.StudentId, c)) return Helpers.Error("forbidden", 403);
            if (r.Status is not ("present" or "absent" or "late" or "excused")) return Helpers.Error("bad_request");
            if (BadDate(r.Date)) return Helpers.Error("bad_date");
            var row = await db.Attendance.FirstOrDefaultAsync(a => a.CourseId == courseId && a.StudentId == r.StudentId && a.Date == r.Date);
            if (r.Status == "present") { if (row != null) db.Attendance.Remove(row); }
            else if (row == null) db.Attendance.Add(new Attendance { CourseId = courseId, StudentId = r.StudentId, Date = r.Date, Status = r.Status });
            else row.Status = r.Status;
            db.Log(p, "attendance", $"course={courseId} student={r.StudentId} {r.Date:yyyy-MM-dd}: {r.Status}");
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapPost("/{courseId:int}/topics", async (int courseId, TopicRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (await Find(db, p, courseId, true) is null) return Helpers.Error("forbidden", 403);
            if (string.IsNullOrWhiteSpace(r.Topic)) return Helpers.Error("required");
            if (BadDate(r.Date)) return Helpers.Error("bad_date");
            var row = await db.Topics.FirstOrDefaultAsync(t => t.CourseId == courseId && t.Date == r.Date);
            if (row == null) db.Topics.Add(new LessonTopic { CourseId = courseId, Date = r.Date, Topic = r.Topic.Trim() });
            else row.Topic = r.Topic.Trim();
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapPost("/{courseId:int}/period", async (int courseId, PeriodRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            var c = await Find(db, p, courseId, true);
            if (c is null || !await InClass(db, r.StudentId, c)) return Helpers.Error("forbidden", 403);
            if (r.Period is < 0 or > 4 || r.Value is < 1 or > 10) return Helpers.Error("bad_mark");
            var row = await db.PeriodGrades.FirstOrDefaultAsync(f => f.CourseId == courseId && f.StudentId == r.StudentId && f.Period == r.Period);
            if (r.Value is null) { if (row != null) db.PeriodGrades.Remove(row); }
            else if (row == null) db.PeriodGrades.Add(new PeriodGrade { CourseId = courseId, StudentId = r.StudentId, Period = r.Period, Value = r.Value.Value });
            else row.Value = r.Value.Value;
            db.Log(p, "period_grade", $"course={courseId} student={r.StudentId} period={r.Period}: {r.Value}");
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapGet("/{courseId:int}/homework", async (int courseId, DiaryDb db, ClaimsPrincipal p) =>
        {
            var c = await Find(db, p, courseId, false);
            if (c is null) return Helpers.Error("forbidden", 403);
            var list = await db.Homeworks.Where(h => h.CourseId == courseId).OrderByDescending(h => h.DueDate).ThenByDescending(h => h.Id).Take(40).ToListAsync();
            var ids = list.Select(h => h.Id).ToList();
            var done = await db.HomeworkDone.Where(d => ids.Contains(d.HomeworkId)).ToListAsync();
            int size = await db.Students.CountAsync(s => s.SchoolClassId == c.SchoolClassId);
            return Results.Ok(list.Select(h => new { h.Id, h.Text, h.AssignedOn, h.DueDate, done = done.Count(d => d.HomeworkId == h.Id), size }));
        });

        g.MapPost("/{courseId:int}/homework", async (int courseId, HomeworkRequest r, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (await Find(db, p, courseId, true) is null) return Helpers.Error("forbidden", 403);
            if (string.IsNullOrWhiteSpace(r.Text)) return Helpers.Error("required");
            if (r.DueDate < SchoolCalendar.Today) return Helpers.Error("bad_date");
            db.Homeworks.Add(new Homework { CourseId = courseId, Text = r.Text.Trim(), AssignedOn = SchoolCalendar.Today, DueDate = r.DueDate });
            db.Log(p, "homework_add", $"course={courseId}");
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        g.MapDelete("/{courseId:int}/homework/{homeworkId:int}", async (int courseId, int homeworkId, DiaryDb db, ClaimsPrincipal p) =>
        {
            if (await Find(db, p, courseId, true) is null) return Helpers.Error("forbidden", 403);
            var h = await db.Homeworks.FirstOrDefaultAsync(x => x.Id == homeworkId && x.CourseId == courseId);
            if (h is null) return Helpers.Error("not_found", 404);
            db.HomeworkDone.RemoveRange(await db.HomeworkDone.Where(d => d.HomeworkId == homeworkId).ToListAsync());
            db.Homeworks.Remove(h);
            db.Log(p, "homework_delete", $"course={courseId}");
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        // Сводка по своему классу для классного руководителя (и для администрации)
        g.MapGet("/class/{classId:int}", async (int classId, int quarter, DiaryDb db, ClaimsPrincipal p) =>
        {
            var c = await db.Classes.FirstOrDefaultAsync(x => x.Id == classId);
            if (c is null) return Helpers.Error("not_found", 404);
            if (p.Role() == Roles.Teacher && c.HomeroomTeacherId != p.UserId()) return Helpers.Error("forbidden", 403);
            return Results.Ok(await DiaryQueries.Scores(db, quarter, classId));
        });

        g.MapGet("/report/{studentId:int}", async (int studentId, DiaryDb db, ClaimsPrincipal p) =>
        {
            var s = await db.Students.Include(x => x.User).Include(x => x.SchoolClass).FirstOrDefaultAsync(x => x.Id == studentId);
            if (s is null) return Helpers.Error("not_found", 404);
            if (p.Role() == Roles.Teacher && s.SchoolClass!.HomeroomTeacherId != p.UserId()) return Helpers.Error("forbidden", 403);
            return Results.Ok(await DiaryQueries.ReportCard(db, s));
        });
    }
}
