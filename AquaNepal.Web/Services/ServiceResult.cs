namespace AquaNepal.Web.Services;

/// <summary>
/// Outcome of a business operation. Controllers translate this into a
/// TempData message and a redirect, so services never touch HTTP.
/// </summary>
public class ServiceResult
{
    private ServiceResult(bool succeeded, string message, IReadOnlyList<string> errors)
    {
        Succeeded = succeeded;
        Message = message;
        Errors = errors;
    }

    public bool Succeeded { get; }
    public string Message { get; }
    public IReadOnlyList<string> Errors { get; }

    public static ServiceResult Ok(string message) =>
        new(true, message, Array.Empty<string>());

    public static ServiceResult Fail(string message) =>
        new(false, message, new[] { message });

    public static ServiceResult Fail(IEnumerable<string> errors)
    {
        var list = errors.ToList();
        return new(false, list.FirstOrDefault() ?? "The operation failed.", list);
    }
}
