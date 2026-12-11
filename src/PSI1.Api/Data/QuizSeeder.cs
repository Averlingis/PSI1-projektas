using Microsoft.EntityFrameworkCore;

using PSI1.Api.Import;
using PSI1.Api.Models;

namespace PSI1.Api.Data;

// Fills an empty database with the built-in quizzes from the JSON files.
public class QuizSeeder
{
    private readonly AppDbContext _db;
    private readonly JsonQuizImporter _importer;

    public QuizSeeder(AppDbContext db, JsonQuizImporter importer)
    {
        _db = db;
        _importer = importer;
    }

    public async Task SeedAsync(string directory)
    {
        // Only an empty database is seeded, so restarting the app doesn't add the quizzes again.
        if (await _db.Quizzes.AnyAsync())
        {
            return;
        }

        // GetFiles returns the files in any order, so they are sorted to give the quizzes the same ids on every machine.
        var seedFiles = Directory.GetFiles(directory, "*.json")
            .OrderBy(path => path, StringComparer.Ordinal);

        var quizzes = new List<Quiz>();
        var errors = new List<string>();

        foreach (var path in seedFiles)
        {
            // useAsync makes the reads really asynchronous instead of blocking a thread while waiting for the disk.
            await using var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);
            var result = await _importer.ImportAsync(stream);

            if (result.IsSuccess)
            {
                quizzes.Add(result.Quiz!);
            }
            else
            {
                foreach (var error in result.Errors)
                {
                    errors.Add($"{Path.GetFileName(path)}: {error.Message}");
                }
            }
        }

        // Every broken file is reported at once, and the app doesn't start with only some of the quizzes.
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Seed data is invalid:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        _db.Quizzes.AddRange(quizzes);
        await _db.SaveChangesAsync();
    }
}
