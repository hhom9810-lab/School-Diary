using Microsoft.EntityFrameworkCore;
using SchoolDiary.Web.Api;
using SchoolDiary.Web.Data;

namespace SchoolDiary.Web.Services;

public static class DiaryQueries
{
    // Табель ученика: средние баллы, итоги четвертей и года по каждому предмету
    public static async Task<List<object>> ReportCard(DiaryDb db, Student student)
    {
        var today = SchoolCalendar.Today;
        var courses = await db.Courses.Include(c => c.Subject).Include(c => c.Teacher)
            .Where(c => c.SchoolClassId == student.SchoolClassId).ToListAsync();
        var marks = await db.Marks.Where(m => m.StudentId == student.Id).ToListAsync();
        var finals = await db.PeriodGrades.Where(f => f.StudentId == student.Id).ToListAsync();

        return courses.OrderBy(c => c.SubjectId).Select(c =>
        {
            var quarters = Enumerable.Range(1, 4).Select(q =>
            {
                var (from, to) = SchoolCalendar.Quarter(q, today);
                double? avg = GradeMath.Average(marks.Where(m => m.CourseId == c.Id && m.Date >= from && m.Date <= to).Select(m => m.Value));
                int? set = finals.FirstOrDefault(f => f.CourseId == c.Id && f.Period == q)?.Value;
                return new { average = avg, final = set ?? GradeMath.Round(avg), manual = set != null };
            }).ToList();
            int? yearSet = finals.FirstOrDefault(f => f.CourseId == c.Id && f.Period == 0)?.Value;
            int? yearCalc = GradeMath.Round(GradeMath.Average(quarters.Where(x => x.final != null).Select(x => x.final!.Value)));
            return (object)new
            {
                courseId = c.Id,
                subject = Helpers.SubjectDto(c.Subject!),
                teacher = c.Teacher!.FullName,
                average = GradeMath.Average(marks.Where(m => m.CourseId == c.Id).Select(m => m.Value)),
                quarters,
                year = yearSet ?? yearCalc
            };
        }).ToList();
    }

    // Рейтинг учеников по среднему баллу за четверть
    public static async Task<List<StudentScore>> Scores(DiaryDb db, int quarter, int? classId = null)
    {
        var (from, to) = SchoolCalendar.Quarter(quarter, SchoolCalendar.Today);
        var students = await db.Students.Include(s => s.User).Include(s => s.SchoolClass)
            .Where(s => classId == null || s.SchoolClassId == classId).ToListAsync();
        var ids = students.Select(s => s.Id).ToList();
        var marks = await db.Marks.Where(m => m.Date >= from && m.Date <= to && (classId == null || ids.Contains(m.StudentId)))
            .Select(m => new { m.StudentId, m.Value }).ToListAsync();
        var absences = await db.Attendance.Where(a => a.Date >= from && a.Date <= to && a.Status == "absent" && (classId == null || ids.Contains(a.StudentId)))
            .Select(a => a.StudentId).ToListAsync();
        var byStudent = marks.ToLookup(m => m.StudentId, m => m.Value);
        var missed = absences.ToLookup(x => x);
        return students.Select(s => new StudentScore(s.Id, s.User!.FullName, $"{s.SchoolClass!.Grade}{s.SchoolClass.Letter}",
                s.SchoolClassId, GradeMath.Average(byStudent[s.Id]), byStudent[s.Id].Count(), missed[s.Id].Count()))
            .OrderByDescending(x => x.Average ?? 0).ThenBy(x => x.Name).ToList();
    }
}

public record StudentScore(int Id, string Name, string ClassName, int ClassId, double? Average, int Marks, int Absences);
