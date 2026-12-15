namespace PSI1.Api.DTOs;

// Everything is nullable and Category and Language are strings,
// because it comes from the user's JSON. QuizBuilder reports what is missing or unknown.
public record QuizDto(
    string? Title,
    string? Description,
    string? Category,
    string? Language,
    IReadOnlyList<QuestionDto?>? Questions
);
