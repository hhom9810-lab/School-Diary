using Microsoft.EntityFrameworkCore;
using SchoolDiary.Web.Data;
using SchoolDiary.Web.Services;

namespace SchoolDiary.Web.Api;

public static class DirectorApi
{
    public static void MapDirector(this IEndpointRouteBuilder app)
    {
        var g = app.ForRoles("/director", Roles.Director, Roles.Admin);

        g.MapGet("/stats", async (int quarter, DiaryDb db) =>
        {
            var (from, to) = SchoolCalendar.Quarter(quarter, SchoolCalendar.Today);
            var scores = await DiaryQueries.Scores(db, quarter);
            var marks = await db.Marks.Where(m => m.Date >= from && m.Date <= to).Select(m => new { m.CourseId, m.Value }).ToListAsync();
            var courses = await db.Courses.Include(c => c.Subject).Include(c => c.Teacher).ToListAsync();
            var topics = await db.Topics.Where(t => t.Date >= from && t.Date <= to).Select(t => t.CourseId).ToListAsync();
            var homework = await db.Homeworks.Where(h => h.AssignedOn >= from && h.AssignedOn <= to).Select(h => h.CourseId).ToListAsync();
            var byCourse = marks.ToLookup(m => m.CourseId, m => m.Value);
            var topicCount = topics.ToLookup(x => x);
            var hwCount = homework.ToLookup(x => x);
            var rated = scores.Where(s => s.Average != null).ToList();

            return Results.Ok(new
            {
                students = scores.Count,
                teachers = await db.Users.CountAsync(u => u.Role == Roles.Teacher && u.IsActive),
                classes = await db.Classes.CountAsync(),
                subjects = await db.Subjects.CountAsync(),
                average = GradeMath.Average(marks.Select(m => m.Value)),
                absences = scores.Sum(s => s.Absences),
                // Качество знаний — доля учеников со средним баллом от 7
                quality = rated.Count == 0 ? 0 : Math.Round(100.0 * rated.Count(s => s.Average >= 7) / rated.Count, 1),
                distribution = Enumerable.Range(1, 10).Select(v => marks.Count(m => m.Value == v)),
                byClass = scores.GroupBy(s => new { s.ClassId, s.ClassName }).Select(x => new
                {
                    x.Key.ClassId, x.Key.ClassName, students = x.Count(), absences = x.Sum(s => s.Absences),
                    average = x.Any(s => s.Average != null) ? Math.Round(x.Where(s => s.Average != null).Average(s => s.Average!.Value), 2) : (double?)null
                }).OrderBy(x => x.ClassId),
                bySubject = courses.GroupBy(c => c.SubjectId).Select(x => new
                {
                    subject = Helpers.SubjectDto(x.First().Subject!),
                    average = GradeMath.Average(x.SelectMany(c => byCourse[c.Id]))
                }).Where(x => x.average != null).OrderByDescending(x => x.average),
                teachersActivity = courses.GroupBy(c => c.TeacherId).Select(x => new
                {
                    name = x.First().Teacher!.FullName,
                    hours = x.Sum(c => c.HoursPerWeek),
                    marks = x.Sum(c => byCourse[c.Id].Count()),
                    topics = x.Sum(c => topicCount[c.Id].Count()),
                    homework = x.Sum(c => hwCount[c.Id].Count()),
                    average = GradeMath.Average(x.SelectMany(c => byCourse[c.Id]))
                }).OrderBy(x => x.name),
                best = rated.Take(15),
                weak = rated.Where(s => s.Average < 5 || s.Absences >= 10).OrderBy(s => s.Average).Take(30)
            });
        });
    }
}
