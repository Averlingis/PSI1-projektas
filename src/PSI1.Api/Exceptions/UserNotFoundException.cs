namespace PSI1.Api.Exceptions;

// Thrown when the user of a valid token no longer exists. AuthExceptionHandler answers it with 401.
public class UserNotFoundException : Exception
{
    public UserNotFoundException() : base("User not found.")
    {
    }
}
