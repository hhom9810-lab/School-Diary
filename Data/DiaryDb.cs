using Microsoft.EntityFrameworkCore;

namespace SchoolDiary.Web.Data;

public class DiaryDb : DbContext
{
    public DiaryDb(DbContextOptions<DiaryDb> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<ParentLink> ParentLinks => Set<ParentLink>();
    public DbSet<TeacherSubject> TeacherSubjects => Set<TeacherSubject>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<ScheduleSlot> Schedule => Set<ScheduleSlot>();
    public DbSet<Mark> Marks => Set<Mark>();
    public DbSet<Attendance> Attendance => Set<Attendance>();
    public DbSet<LessonTopic> Topics => Set<LessonTopic>();
    public DbSet<Homework> Homeworks => Set<Homework>();
    public DbSet<HomeworkDone> HomeworkDone => Set<HomeworkDone>();
    public DbSet<PeriodGrade> PeriodGrades => Set<PeriodGrade>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<AuditEntry> Audit => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(x => x.Login).IsUnique();
        b.Entity<Student>().HasIndex(x => x.UserId).IsUnique();
        b.Entity<SchoolClass>().HasIndex(x => new { x.Grade, x.Letter }).IsUnique();
        b.Entity<Course>().HasIndex(x => new { x.SchoolClassId, x.SubjectId }).IsUnique();
        b.Entity<Mark>().HasIndex(x => new { x.CourseId, x.Date });
        b.Entity<Mark>().HasIndex(x => x.StudentId);
        b.Entity<Attendance>().HasIndex(x => new { x.StudentId, x.CourseId, x.Date }).IsUnique();
        b.Entity<LessonTopic>().HasIndex(x => new { x.CourseId, x.Date }).IsUnique();
        b.Entity<HomeworkDone>().HasIndex(x => new { x.HomeworkId, x.StudentId }).IsUnique();
        b.Entity<PeriodGrade>().HasIndex(x => new { x.StudentId, x.CourseId, x.Period }).IsUnique();
    }
}
