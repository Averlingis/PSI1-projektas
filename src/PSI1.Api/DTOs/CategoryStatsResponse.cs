using PSI1.Api.Models;

namespace PSI1.Api.DTOs;

// Accuracy is from 0 to 1, or null when nothing is answered. HasEnoughData is false below ProgressAnalyzer.MinAnswered answers.
public record CategoryStatsResponse(
    Category Category,
    int Answered,
    int Correct,
    double? Accuracy,
    bool HasEnoughData
);
