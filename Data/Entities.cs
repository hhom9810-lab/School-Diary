namespace SchoolDiary.Web.Data;

// Роли пользователей системы
public static class Roles
{
    public const string Admin = "admin";
    public const string Director = "director";
    public const string Teacher = "teacher";
    public const string Student = "student";
    public const string Parent = "parent";
    public static readonly string[] All = { Admin, Director, Teacher, Student, Parent };
}

public class User
{
    public int Id { get; set; }
    public string Login { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Student;
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class Subject
{
    public int Id { get; set; }
    public string NameRu { get; set; } = "";
    public string NameTg { get; set; } = "";
    public int MinGrade { get; set; } = 1;   // с какого класса преподаётся
    public int MaxGrade { get; set; } = 11;  // по какой класс
}

public class SchoolClass
{
    public int Id { get; set; }
    public int Grade { get; set; }
    public string Letter { get; set; } = "";
    public string Room { get; set; } = "";
    public int? HomeroomTeacherId { get; set; }
    public User? HomeroomTeacher { get; set; }
}

public class Student
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int SchoolClassId { get; set; }
    public SchoolClass? SchoolClass { get; set; }
    public DateOnly BirthDate { get; set; }
}

public class ParentLink
{
    public int Id { get; set; }
    public int ParentId { get; set; }   // User.Id родителя
    public int StudentId { get; set; }
}

public class TeacherSubject
{
    public int Id { get; set; }
    public int TeacherId { get; set; }  // User.Id учителя
    public int SubjectId { get; set; }
}

// Нагрузка: какой учитель какой предмет ведёт в каком классе
public class Course
{
    public int Id { get; set; }
    public int SchoolClassId { get; set; }
    public SchoolClass? SchoolClass { get; set; }
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public int TeacherId { get; set; }
    public User? Teacher { get; set; }
    public int HoursPerWeek { get; set; } = 2;
}

public class ScheduleSlot
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int Day { get; set; }      // 1 = понедельник ... 6 = суббота
    public int Number { get; set; }   // номер урока 1..7
    public string Room { get; set; } = "";
}

public class Mark
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int CourseId { get; set; }
    public DateOnly Date { get; set; }
    public int Value { get; set; }              // 1..10
    public string Type { get; set; } = "answer"; // answer, homework, test, control, project
    public string Comment { get; set; } = "";
}

public class Attendance
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int CourseId { get; set; }
    public DateOnly Date { get; set; }
    public string Status { get; set; } = "absent"; // absent, late, excused
}

public class LessonTopic
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public DateOnly Date { get; set; }
    public string Topic { get; set; } = "";
}

public class Homework
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public DateOnly AssignedOn { get; set; }
    public DateOnly DueDate { get; set; }
    public string Text { get; set; } = "";
}

public class HomeworkDone
{
    public int Id { get; set; }
    public int HomeworkId { get; set; }
    public int StudentId { get; set; }
}

public class PeriodGrade
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int CourseId { get; set; }
    public int Period { get; set; }   // 1..4 — четверть, 0 — годовая
    public int Value { get; set; }
}

public class Announcement
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Audience { get; set; } = "all"; // all, teachers, students, parents, class
    public int? SchoolClassId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Message
{
    public int Id { get; set; }
    public int FromId { get; set; }
    public int ToId { get; set; }
    public string Text { get; set; } = "";
    public DateTime SentAt { get; set; }
    public bool IsRead { get; set; }
}

public class AuditEntry
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
    public DateTime At { get; set; }
}
