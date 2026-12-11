using PSI1.Api.Models;

namespace PSI1.Api.DTOs;

// Strongest and Weakest are null when fewer than two categories have enough answers, or those categories all have the same accuracy.
public record ProgressResponse(
    List<CategoryStatsResponse> Categories,
    Category? Strongest,
    Category? Weakest
);
