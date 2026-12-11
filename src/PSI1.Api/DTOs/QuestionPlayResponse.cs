namespace PSI1.Api.DTOs;

// The options are sent as texts only, so the player can't see which one is correct.
public record QuestionPlayResponse(
    int Position,
    string QuestionText,
    List<string> Options
);
