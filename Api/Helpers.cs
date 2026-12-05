using System.Security.Claims;
using SchoolDiary.Web.Data;

namespace SchoolDiary.Web.Api;

public static class Helpers
{
    public static int UserId(this ClaimsPrincipal p) => int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public static string Role(this ClaimsPrincipal p) => p.FindFirstValue(ClaimTypes.Role)!;

    // Ошибки возвращаются кодом, а текст на нужном языке подставляет фронтенд
    public static IResult Error(string code, int status = 400) => Results.Json(new { error = code }, statusCode: status);

    public static void Log(this DiaryDb db, ClaimsPrincipal user, string action, string details) =>
        db.Audit.Add(new AuditEntry { UserId = user.UserId(), Action = action, Details = details, At = DateTime.Now });

    public static RouteGroupBuilder ForRoles(this IEndpointRouteBuilder app, string prefix, params string[] roles)
    {
        var group = app.MapGroup(prefix);
        group.RequireAuthorization(p => p.RequireRole(roles));
        return group;
    }

    public static object ClassDto(SchoolClass c) => new { c.Id, c.Grade, c.Letter, name = $"{c.Grade}{c.Letter}", c.Room, c.HomeroomTeacherId };
    public static object SubjectDto(Subject s) => new { s.Id, s.NameRu, s.NameTg, s.MinGrade, s.MaxGrade };
}
