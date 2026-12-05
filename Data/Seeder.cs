using SchoolDiary.Web.Services;

namespace SchoolDiary.Web.Data;

// Первичное заполнение базы: 500 учеников, 22 класса, все предметы и учителя
public static class Seeder
{
    public const int StudentCount = 500;

    // название RU, название TG, классы с..по, часов в неделю
    private static readonly (string Ru, string Tg, int Min, int Max, int Hours)[] SubjectList =
    {
        ("Алифбо и чтение", "Алифбо ва хониш", 1, 4, 5),
        ("Таджикский язык", "Забони тоҷикӣ", 1, 11, 3),
        ("Таджикская литература", "Адабиёти тоҷик", 5, 11, 2),
        ("Русский язык", "Забони русӣ", 2, 11, 2),
        ("Английский язык", "Забони англисӣ", 3, 11, 2),
        ("Математика", "Математика", 1, 6, 5),
        ("Алгебра", "Алгебра", 7, 11, 3),
        ("Геометрия", "Геометрия", 7, 11, 2),
        ("Информатика", "Технологияи иттилоотӣ", 7, 11, 1),
        ("Естествознание", "Табиатшиносӣ", 1, 5, 2),
        ("Физика", "Физика", 7, 11, 2),
        ("Астрономия", "Астрономия", 11, 11, 1),
        ("Химия", "Химия", 8, 11, 2),
        ("Биология", "Биология", 6, 11, 2),
        ("География", "География", 6, 11, 2),
        ("История таджикского народа", "Таърихи халқи тоҷик", 5, 11, 2),
        ("Всемирная история", "Таърихи умумӣ", 5, 11, 1),
        ("Основы государства и права", "Асосҳои давлат ва ҳуқуқ", 8, 11, 1),
        ("Основы экономики", "Асосҳои иқтисодиёт", 10, 11, 1),
        ("Экология", "Экология", 9, 9, 1),
        ("Алфавит предков (персидская письменность)", "Алифбои ниёгон", 5, 9, 1),
        ("Изобразительное искусство", "Санъати тасвирӣ", 1, 6, 1),
        ("Черчение", "Нақшакашӣ", 8, 9, 1),
        ("Музыка и пение", "Суруд ва мусиқӣ", 1, 6, 1),
        ("Технология (труд)", "Технология (меҳнат)", 1, 9, 1),
        ("Физическая культура", "Тарбияи ҷисмонӣ", 1, 11, 2),
        ("Начальная военная подготовка", "Омодагии ибтидоии ҳарбӣ", 10, 11, 1),
    };

    private static readonly string[] BoyNames = { "Алиҷон", "Фаррух", "Далер", "Сомон", "Рустам", "Ҷамшед", "Парвиз", "Шаҳром", "Некрӯз", "Фирӯз", "Баҳром", "Илҳом", "Муҳаммад", "Умед", "Суҳроб", "Манучеҳр", "Сиёвуш", "Хуршед", "Анушервон", "Исмоил" };
    private static readonly string[] GirlNames = { "Мадина", "Нигина", "Шаҳноза", "Фарзона", "Парвина", "Ситора", "Заррина", "Малика", "Гулнора", "Сабрина", "Меҳрубон", "Нозанин", "Таҳмина", "Фирӯза", "Маҳина", "Ойша", "Дилноза", "Рухшона", "Зебо", "Анора" };
    private static readonly string[] Surnames = { "Раҳимов", "Назаров", "Каримов", "Шарипов", "Саидов", "Ҳасанов", "Юсупов", "Қодиров", "Мирзоев", "Давлатов", "Сафаров", "Холиқов", "Ғафуров", "Раҷабов", "Умаров", "Бобоев", "Ашӯров", "Зоиров", "Исмоилов", "Тошматов", "Файзуллоев", "Ҷӯраев", "Олимов", "Султонов", "Нуров" };
    private static readonly string[] Fathers = { "Аҳмад", "Карим", "Саид", "Раҳмат", "Ҳаким", "Азиз", "Наим", "Шариф", "Собир", "Ҷалол" };

    public static void Seed(DiaryDb db)
    {
        if (db.Users.Any()) return;
        var rnd = new Random(2026);
        var today = SchoolCalendar.Today;
        int year = SchoolCalendar.StartYear(today);

        // Для демонстрации хэш вычисляется один раз на каждый стандартный пароль
        string adminHash = Passwords.Hash("admin123");
        string directorHash = Passwords.Hash("director123");
        string teacherHash = Passwords.Hash("teacher123");
        string studentHash = Passwords.Hash("student123");
        string parentHash = Passwords.Hash("parent123");

        string Name(bool girl, string surname) =>
            $"{surname}{(girl ? "а" : "")} {(girl ? GirlNames : BoyNames)[rnd.Next(20)]}";
        string Phone() => $"+992 9{rnd.Next(0, 10)} {rnd.Next(100, 1000)} {rnd.Next(10, 100)} {rnd.Next(10, 100)}";

        var admin = new User { Login = "admin", PasswordHash = adminHash, Role = Roles.Admin, FullName = "Администратори система", Phone = Phone() };
        var director = new User { Login = "director", PasswordHash = directorHash, Role = Roles.Director, FullName = "Каримов Фаррух Саидович", Phone = Phone() };
        db.Users.AddRange(admin, director);

        var subjects = SubjectList.Select(s => new Subject { NameRu = s.Ru, NameTg = s.Tg, MinGrade = s.Min, MaxGrade = s.Max }).ToList();
        db.Subjects.AddRange(subjects);
        db.SaveChanges();

        var classes = new List<SchoolClass>();
        for (int g = 1; g <= 11; g++)
            foreach (var letter in new[] { "А", "Б" })
                classes.Add(new SchoolClass { Grade = g, Letter = letter, Room = (100 * ((g - 1) / 4 + 1) + classes.Count % 8 + 1).ToString() });

        // Учителя: у каждого предмета не менее одного, нагрузка — до 24 часов в неделю
        var teachers = new List<User>();
        var pools = new List<List<(User Teacher, int[] Load)>>();
        for (int i = 0; i < subjects.Count; i++)
        {
            int hours = classes.Count(c => c.Grade >= subjects[i].MinGrade && c.Grade <= subjects[i].MaxGrade) * SubjectList[i].Hours;
            int need = Math.Max(1, (int)Math.Ceiling(hours / 22.0));
            var pool = new List<(User, int[])>();
            for (int t = 0; t < need; t++)
            {
                bool woman = rnd.Next(100) < 60;
                int n = teachers.Count + 1;
                string fullName;
                do fullName = $"{Name(woman, Surnames[rnd.Next(Surnames.Length)])} {Fathers[rnd.Next(Fathers.Length)]}{(woman ? "овна" : "ович")}";
                while (teachers.Any(x => x.FullName == fullName));
                var u = new User { Login = $"teacher{n}", PasswordHash = teacherHash, Role = Roles.Teacher, Phone = Phone(), FullName = fullName };
                teachers.Add(u);
                pool.Add((u, new int[1]));
            }
            pools.Add(pool);
        }
        // Демонстрационный teacher1 — учитель алгебры, чтобы журнал сразу был с оценками
        var algebra = pools[subjects.FindIndex(x => x.NameRu == "Алгебра")][0].Teacher;
        (teachers[0].Login, algebra.Login) = (algebra.Login, teachers[0].Login);
        db.Users.AddRange(teachers);
        db.SaveChanges();
        for (int i = 0; i < subjects.Count; i++)
            foreach (var p in pools[i])
                db.TeacherSubjects.Add(new TeacherSubject { TeacherId = p.Teacher.Id, SubjectId = subjects[i].Id });

        for (int i = 0; i < classes.Count; i++) classes[i].HomeroomTeacherId = teachers[i].Id;
        db.Classes.AddRange(classes);
        db.SaveChanges();

        var courses = new List<Course>();
        foreach (var c in classes)
            for (int i = 0; i < subjects.Count; i++)
            {
                if (c.Grade < subjects[i].MinGrade || c.Grade > subjects[i].MaxGrade) continue;
                var p = pools[i].OrderBy(x => x.Load[0]).First();
                p.Load[0] += SubjectList[i].Hours;
                courses.Add(new Course { SchoolClassId = c.Id, SubjectId = subjects[i].Id, TeacherId = p.Teacher.Id, HoursPerWeek = SubjectList[i].Hours });
            }
        db.Courses.AddRange(courses);
        db.SaveChanges();

        // Расписание без накладок: учитель и класс не могут быть заняты дважды в один урок
        var slots = new List<ScheduleSlot>();
        var teacherBusy = new HashSet<(int, int, int)>();
        var classBusy = new HashSet<(int, int, int)>();
        var roomOf = classes.ToDictionary(c => c.Id, c => c.Room);
        foreach (var course in courses.OrderByDescending(c => courses.Where(x => x.TeacherId == c.TeacherId).Sum(x => x.HoursPerWeek)).ThenByDescending(c => c.HoursPerWeek))
        {
            var usedDays = new Dictionary<int, int>();
            for (int h = 0; h < course.HoursPerWeek; h++)
            {
                var free = (from n in Enumerable.Range(1, 7)
                            from d in Enumerable.Range(1, 6)
                            where !teacherBusy.Contains((course.TeacherId, d, n)) && !classBusy.Contains((course.SchoolClassId, d, n))
                            orderby usedDays.GetValueOrDefault(d), n, classBusy.Count(x => x.Item1 == course.SchoolClassId && x.Item2 == d)
                            select (d, n)).FirstOrDefault();
                if (free.d == 0) continue;
                teacherBusy.Add((course.TeacherId, free.d, free.n));
                classBusy.Add((course.SchoolClassId, free.d, free.n));
                usedDays[free.d] = usedDays.GetValueOrDefault(free.d) + 1;
                slots.Add(new ScheduleSlot { CourseId = course.Id, Day = free.d, Number = free.n, Room = roomOf[course.SchoolClassId] });
            }
        }
        db.Schedule.AddRange(slots);

        // 500 учеников, поровну по классам
        var students = new List<Student>();
        var parents = new List<(User Parent, Student Child)>();
        for (int i = 0; i < StudentCount; i++)
        {
            var c = classes[(i + 16) % classes.Count]; // student1 оказывается в 9А
            bool girl = rnd.Next(2) == 0;
            string surname = Surnames[rnd.Next(Surnames.Length)];
            var u = new User { Login = $"student{i + 1}", PasswordHash = studentHash, Role = Roles.Student, FullName = Name(girl, surname), Phone = "" };
            var s = new Student { User = u, SchoolClassId = c.Id, BirthDate = new DateOnly(year - 6 - c.Grade, rnd.Next(1, 13), rnd.Next(1, 28)) };
            students.Add(s);
            if (i < 100)
                parents.Add((new User { Login = $"parent{i + 1}", PasswordHash = parentHash, Role = Roles.Parent, Phone = Phone(), FullName = $"{surname} {Fathers[rnd.Next(Fathers.Length)]}" }, s));
        }
        db.Students.AddRange(students);
        db.Users.AddRange(parents.Select(p => p.Parent));
        db.SaveChanges();
        db.ParentLinks.AddRange(parents.Select(p => new ParentLink { ParentId = p.Parent.Id, StudentId = p.Child.Id }));

        // Оценки, посещаемость, темы уроков и задания с начала учебного года
        var marks = new List<Mark>();
        var absences = new List<Attendance>();
        var topics = new List<LessonTopic>();
        var homework = new List<Homework>();
        var gradeOfClass = classes.ToDictionary(c => c.Id, c => c.Grade);
        var level = students.ToDictionary(s => s.Id, _ => 4.5 + rnd.NextDouble() * 4.5);
        var slotsByCourse = slots.GroupBy(s => s.CourseId).ToDictionary(g => g.Key, g => g.Select(x => x.Day).Distinct().ToList());
        var begin = new DateOnly(year, 9, 1);
        string[] types = { "answer", "answer", "homework", "test", "control" };

        foreach (var course in courses)
        {
            if (!slotsByCourse.TryGetValue(course.Id, out var days)) continue;
            var pupils = students.Where(s => s.SchoolClassId == course.SchoolClassId).ToList();
            var dates = new List<DateOnly>();
            for (var d = begin; d <= today; d = d.AddDays(1))
                if (days.Contains(SchoolCalendar.DayNumber(d))) dates.Add(d);
            int lesson = 0;
            foreach (var date in dates)
            {
                lesson++;
                topics.Add(new LessonTopic { CourseId = course.Id, Date = date, Topic = $"Дарси {lesson}" });
                foreach (var s in pupils)
                {
                    if (rnd.Next(100) < 3)
                    {
                        absences.Add(new Attendance { StudentId = s.Id, CourseId = course.Id, Date = date, Status = new[] { "absent", "late", "excused" }[rnd.Next(3)] });
                        continue;
                    }
                    if (gradeOfClass[course.SchoolClassId] > 1 && rnd.Next(100) < 22)
                        marks.Add(new Mark { StudentId = s.Id, CourseId = course.Id, Date = date, Type = types[rnd.Next(types.Length)], Value = Math.Clamp((int)Math.Round(level[s.Id] + rnd.NextDouble() * 4 - 2), 2, 10) });
                }
            }
            foreach (var date in dates.TakeLast(3))
                homework.Add(new Homework { CourseId = course.Id, AssignedOn = date, DueDate = date.AddDays(7), Text = $"Машқи {rnd.Next(1, 200)}, саҳ. {rnd.Next(5, 180)}. Қоидаро аз ёд кунед." });
        }
        db.Marks.AddRange(marks);
        db.Attendance.AddRange(absences);
        db.Topics.AddRange(topics);
        db.Homeworks.AddRange(homework);

        // Итоги I четверти
        var (q1From, q1To) = SchoolCalendar.Quarter(1, today);
        if (today > q1To)
            db.PeriodGrades.AddRange(marks.Where(m => m.Date >= q1From && m.Date <= q1To)
                .GroupBy(m => (m.StudentId, m.CourseId))
                .Select(g => new PeriodGrade { StudentId = g.Key.StudentId, CourseId = g.Key.CourseId, Period = 1, Value = GradeMath.Round(g.Average(x => x.Value))!.Value }));

        db.Announcements.AddRange(
            new Announcement { AuthorId = director.Id, Audience = "all", CreatedAt = DateTime.Now.AddDays(-3), Title = "Маҷлиси падару модарон / Родительское собрание", Body = "Рӯзи шанбе соати 14:00 дар толори мактаб.\nВ субботу в 14:00 в актовом зале школы." },
            new Announcement { AuthorId = director.Id, Audience = "teachers", CreatedAt = DateTime.Now.AddDays(-1), Title = "Шӯрои педагогӣ / Педсовет", Body = "Ҷамъбасти чоряки якум. Подведение итогов первой четверти." },
            new Announcement { AuthorId = admin.Id, Audience = "students", CreatedAt = DateTime.Now.AddDays(-6), Title = "Олимпиадаи фаннӣ / Предметная олимпиада", Body = "Барои иштирок ба роҳбари синф муроҷиат кунед. Запись у классного руководителя." });
        db.SaveChanges();
    }
}
