namespace PSI1.Api.DTOs;

// NextQuestionIndex is counted from 0, and null when every question is answered.
public record QuizProgressResponse(
    int? NextQuestionIndex,
    int AnsweredCount,
    int TotalQuestions
);
