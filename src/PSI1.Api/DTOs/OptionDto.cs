namespace PSI1.Api.DTOs;

// Text is nullable, because it comes from the user's JSON. 
// QuizBuilder reports it when it's missing. A missing IsCorrect counts as false.
public record OptionDto(
    string? Text,
    bool IsCorrect
);