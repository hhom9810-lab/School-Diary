namespace SchoolDiary.Web.Services;

// Учебный год и четверти. Даты можно изменить под приказ своей школы.
public static class SchoolCalendar
{
    public static int StartYear(DateOnly d) => d.Month >= 8 ? d.Year : d.Year - 1;

    public static (DateOnly From, DateOnly To) Quarter(int quarter, DateOnly today)
    {
        int y = StartYear(today);
        return quarter switch
        {
            1 => (new DateOnly(y, 9, 1), new DateOnly(y, 11, 8)),
            2 => (new DateOnly(y, 11, 9), new DateOnly(y, 12, 31)),
            3 => (new DateOnly(y + 1, 1, 1), new DateOnly(y + 1, 3, 31)),
            _ => (new DateOnly(y + 1, 4, 1), new DateOnly(y + 1, 8, 31)),
        };
    }

    public static int CurrentQuarter(DateOnly d)
    {
        for (int q = 1; q <= 4; q++)
        {
            var (from, to) = Quarter(q, d);
            if (d >= from && d <= to) return q;
        }
        return 1;
    }

    public static int DayNumber(DateOnly d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
}

public static class GradeMath
{
    public static double? Average(IEnumerable<int> values)
    {
        var list = values.ToList();
        return list.Count == 0 ? null : Math.Round(list.Average(), 2);
    }

    // 7,5 -> 8 (округление «от нуля»)
    public static int? Round(double? v) => v is null ? null : (int)Math.Round(v.Value, MidpointRounding.AwayFromZero);
}
