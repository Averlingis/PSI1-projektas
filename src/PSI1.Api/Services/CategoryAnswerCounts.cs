using PSI1.Api.Models;

namespace PSI1.Api.Services;

// How many questions of one category the user answered, and how many of them correctly. ProgressAnalyzer works from these.
public record CategoryAnswerCounts(
    Category Category,
    int Answered,
    int Correct
);
