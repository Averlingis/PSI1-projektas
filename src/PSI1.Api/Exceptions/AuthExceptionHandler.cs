using Microsoft.AspNetCore.Diagnostics;

namespace PSI1.Api.Exceptions;

// Answers the auth exceptions with 401 and their message, so controllers don't need try/catch for them.
public class AuthExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Other exceptions are left to the next handler.
        if (exception is not (InvalidTokenException or UserNotFoundException))
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await httpContext.Response.WriteAsJsonAsync(new { message = exception.Message }, cancellationToken);

        return true;
    }
}
