using System.Text.Json;

using PSI1.Api.DTOs;
using PSI1.Api.QuizBuilding;

namespace PSI1.Api.Import;

// Reads a quiz from a JSON file and builds it with QuizBuilder. The seed quizzes are loaded with it.
public class JsonQuizImporter
{
    // Web defaults read camelCase names, the same way the API reads requests.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    
    private readonly QuizBuilder _builder;

    public JsonQuizImporter(QuizBuilder builder)
    {
        _builder = builder;
    }

    public async Task<QuizBuildResult> ImportAsync(Stream stream)
    {
        QuizDto? dto;

        try
        {
            dto = await JsonSerializer.DeserializeAsync<QuizDto>(stream, JsonOptions);
        }
        catch (JsonException)
        {
            return new QuizBuildResult(null, [new QuizError(null, "The file is not valid JSON.")]);
        }

        if (dto is null)
        {
            return new QuizBuildResult(null, [new QuizError(null, "The file does not contain a quiz.")]);
        }

        // Imported quizzes have no owner, so they are public for everyone.
        return _builder.Build(dto);
    }
}