namespace PSI1.Api.Exceptions;

// Thrown when the token has no numeric user id. AuthExceptionHandler answers it with 401.
public class InvalidTokenException : Exception
{
    public InvalidTokenException() : base("Invalid or missing token.")
    {
    }
}
