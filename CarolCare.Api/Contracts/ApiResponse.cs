namespace CarolCare.Api.Contracts;

public sealed record ApiError(string Code, string Message);

public sealed record ApiResponse<T>(
    int Status,
    bool Success,
    T? Data,
    ApiError? Error,
    IReadOnlyDictionary<string, object?>? Meta)
{
    public static ApiResponse<T> Ok(int status, T data) => new(status, true, data, null, null);
    public static ApiResponse<T> Fail(int status, string code, string message) =>
        new(status, false, default, new ApiError(code, message), null);
}
