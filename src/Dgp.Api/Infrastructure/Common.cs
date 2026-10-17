using System.Security.Claims;
using Dgp.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Dgp.Api.Infrastructure;

/// <summary>Business-rule violation that should reach the client as a 4xx problem response.</summary>
public class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static AppException NotFound(string what) => new(StatusCodes.Status404NotFound, $"{what} was not found.");
    public static AppException Forbidden(string message = "You are not allowed to perform this action.") => new(StatusCodes.Status403Forbidden, message);
    public static AppException BadRequest(string message) => new(StatusCodes.Status400BadRequest, message);
    public static AppException Conflict(string message) => new(StatusCodes.Status409Conflict, message);
}

public class AppExceptionHandler(ILogger<AppExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not AppException app)
        {
            logger.LogError(exception, "Unhandled error on {Path}", http.Request.Path);
            return false;
        }

        http.Response.StatusCode = app.StatusCode;
        await http.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = app.StatusCode,
            Title = ReasonPhrase(app.StatusCode),
            Detail = app.Message,
        }, ct);
        return true;
    }

    private static string ReasonPhrase(int status) => status switch
    {
        400 => "Bad Request",
        403 => "Forbidden",
        404 => "Not Found",
        409 => "Conflict",
        _ => "Error",
    };
}

public static class Roles
{
    public const string Student = nameof(UserRole.Student);
    public const string Academic = nameof(UserRole.AcademicStaff);
    public const string Technical = nameof(UserRole.TechnicalStaff);
    public const string Requesters = Student + "," + Academic;
}

public static class ClaimsExtensions
{
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw AppException.Forbidden());

    public static UserRole GetRole(this ClaimsPrincipal user) =>
        Enum.Parse<UserRole>(user.FindFirstValue(ClaimTypes.Role) ?? throw AppException.Forbidden());

    public static bool IsTechnical(this ClaimsPrincipal user) => user.IsInRole(Roles.Technical);
}

/// <summary>Who is acting, passed from controllers into services so services stay HTTP-agnostic.</summary>
public record Actor(int Id, UserRole Role)
{
    public bool IsTechnical => Role == UserRole.TechnicalStaff;

    public static Actor From(ClaimsPrincipal user) => new(user.GetUserId(), user.GetRole());
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
