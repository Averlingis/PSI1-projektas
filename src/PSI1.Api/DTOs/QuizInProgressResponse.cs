namespace PSI1.Api.DTOs;

// The unfinished quiz the user answered most recently, for the "Continue quiz" button.
public record QuizInProgressResponse(
    int QuizId,
    string Title
);
