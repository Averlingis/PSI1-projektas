using PSI1.Api.Models;

namespace PSI1.Api.QuizBuilding;

// Either the built quiz or every error found in it, so the user sees all problems at once instead of one per try.
public record QuizBuildResult(
    Quiz? Quiz,
    IReadOnlyList<QuizError> Errors
)
{
    public bool IsSuccess => Quiz is not null;
}
