using System.Diagnostics.Metrics;

using PSI1.Api.Multiplayer;

namespace PSI1.Api.Services;

// app's own metrics sent to Grafana
public class AppMetrics
{
    public const string MeterName = "PSI1.Api";

    private readonly Counter<long> _quizzesCompleted;

    public AppMetrics(IMeterFactory meterFactory, LobbyStore lobbyStore)
    {
        var meter = meterFactory.Create(MeterName);

        _quizzesCompleted = meter.CreateCounter<long>("quizzes.completed", description: "Quizzes completed by users");

        meter.CreateObservableGauge("lobbies.active", () => lobbyStore.Count, description: "Multiplayer lobbies right now");
    }

    public void QuizCompleted() => _quizzesCompleted.Add(1);
}