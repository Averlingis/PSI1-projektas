namespace PSI1.Api.DTOs;

// Everything is nullable, because it comes from the user's JSON. QuizBuilder reports what is missing.
public record QuestionDto(
    string? Text,
    IReadOnlyList<OptionDto?>? Options
);
