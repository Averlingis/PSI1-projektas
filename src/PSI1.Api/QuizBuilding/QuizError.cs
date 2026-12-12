namespace PSI1.Api.QuizBuilding;

// One problem in a quiz the user sent.
// Location is the question's number counted from 1, as the user sees it, or null when the problem is in the quiz itself.
public record QuizError(
    int? Location,
    string Message
);
