namespace ResQ.Application.Common;

// The answer a service gives back to the controller: did it work, and if not, why?
public enum ResultStatus { Ok, NotFound, Forbidden, BadRequest }

public record ServiceResult<T>(ResultStatus Status, T? Data = default, string? Message = null)
{
    public static ServiceResult<T> Ok(T data) => new(ResultStatus.Ok, data);
    public static ServiceResult<T> NotFound(string message = "Not found.") => new(ResultStatus.NotFound, default, message);
    public static ServiceResult<T> Forbidden(string message) => new(ResultStatus.Forbidden, default, message);
    public static ServiceResult<T> BadRequest(string message) => new(ResultStatus.BadRequest, default, message);
}
