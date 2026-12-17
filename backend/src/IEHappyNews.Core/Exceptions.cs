namespace IEHappyNews.Core;

/// <summary>Base class for expected, user-facing errors. Mapped to ProblemDetails by the API.</summary>
public abstract class AppException(string message) : Exception(message)
{
    public abstract int StatusCode { get; }
}

public class NotFoundException(string message = "The requested item was not found.") : AppException(message)
{
    public override int StatusCode => 404;
}

public class AppValidationException : AppException
{
    public AppValidationException(string message) : base(message) { }
    public AppValidationException(string field, string message) : base(message)
    {
        Errors[field] = [message];
    }
    public Dictionary<string, string[]> Errors { get; } = new();
    public override int StatusCode => 400;
}

public class ConflictException(string message, object? data = null) : AppException(message)
{
    public override int StatusCode => 409;
    public object? Payload { get; } = data;
}

public class ForbiddenException(string message = "You do not have access to this resource.") : AppException(message)
{
    public override int StatusCode => 403;
}
