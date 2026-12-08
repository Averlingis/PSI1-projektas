using PSI1.Api.Models;

namespace PSI1.Api.Multiplayer;

// Quiz data copy used for a lobby, not a DB entity.
public record LobbyQuiz(
    int QuizId,
    string Title,
    int QuestionCount,
    Language Language,
    Category Category
);