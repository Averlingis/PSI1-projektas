using PSI1.Api.DTOs;
using PSI1.Api.Helpers;
using PSI1.Api.Models;

namespace PSI1.Api.QuizBuilding;

// Turns a quiz the user sent into a Quiz and collects every error instead of stopping at the first one.
public class QuizBuilder
{
    public QuizBuildResult Build(QuizDto dto, int? ownerId = null, bool isPublic = true)
    {
        var errors = new List<QuizError>();

        if (!EnumValues<Category>.TryParse(dto.Category, out var category))
        {
            errors.Add(new QuizError(null, $"Unknown or missing category: '{dto.Category}'."));
        }

        if (!EnumValues<Language>.TryParse(dto.Language, out var language))
        {
            errors.Add(new QuizError(null, $"Unknown or missing language: '{dto.Language}'."));
        }

        var questions = new List<Question>();
        // A missing list counts as empty, so the Quiz and Question checks report it with their usual message.
        var questionDtos = dto.Questions ?? [];

        for (var i = 0; i < questionDtos.Count; i++)
        {
            var questionDto = questionDtos[i];
            if (questionDto is null)
            {
                errors.Add(new QuizError(i + 1, "Question cannot be null."));
                continue;
            }

            // The model constructors check the values and throw, so each problem becomes an error with the question's number.
            try
            {
                // The ! only quiets the compiler. The constructors reject a missing text with a clear message.
                var options = (questionDto.Options ?? [])
                    .Select(o => o ?? throw new ArgumentException("Options cannot contain null items."))
                    .Select(o => new AnswerOption(o.Text!, o.IsCorrect))
                    .ToList();

                questions.Add(new Question(questionDto.Text!, options));
            }
            catch (ArgumentException ex)
            {
                errors.Add(new QuizError(i + 1, ex.Message));
            }
        }

        if (errors.Count > 0)
        {
            return new QuizBuildResult(null, errors);
        }

        try
        {
            var quiz = new Quiz(
                title: dto.Title!,
                description: dto.Description,
                category: category,
                language: language,
                questions: questions,
                ownerId: ownerId,
                isPublic: isPublic);
                
            return new QuizBuildResult(quiz, []);
        }
        catch (ArgumentException ex)
        {
            return new QuizBuildResult(null, [new QuizError(null, ex.Message)]);
        }
    }
}