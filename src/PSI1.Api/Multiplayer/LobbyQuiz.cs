using PSI1.Api.Models;

namespace PSI1.Api.Multiplayer;

// A copy of the quiz details a lobby needs. 
// The lobby lives in memory longer than one request, so it keeps a copy instead of the database entity.
public record LobbyQuiz(
    int QuizId,
    string Title,
    int QuestionCount,
    Language Language,
    Category Category
);