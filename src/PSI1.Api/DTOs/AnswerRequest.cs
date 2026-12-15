namespace PSI1.Api.DTOs;

public record AnswerRequest(
    // The index of the chosen option, counted from 0.
    int SelectedOptionIndex
);
