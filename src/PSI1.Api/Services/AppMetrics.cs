using System.Diagnostics.Metrics;

using PSI1.Api.Multiplayer;

namespace PSI1.Api.Services;

// The app's own metrics, sent to Grafana with OpenTelemetry.
public class AppMetrics
{
    // Program.cs registers this name with OpenTelemetry, and the tests listen to it.
    public const string MeterName = "PSI1.Api";

    private readonly Counter<long> _quizzesCompleted;

    public AppMetrics(IMeterFactory meterFactory, LobbyStore lobbyStore)
    {
        var meter = meterFactory.Create(MeterName);

        // Prometheus shows it as quizzes_completed_total.
        _quizzesCompleted = meter.CreateCounter<long>("quizzes.completed", description: "Quizzes completed by users");

        // A gauge reads the current count each time the metrics are exported,
        // so nothing has to update it. Prometheus shows it as lobbies_active.
        meter.CreateObservableGauge("lobbies.active", () => lobbyStore.Count, description: "Multiplayer lobbies right now");
    }

    public void QuizCompleted() => _quizzesCompleted.Add(1);
}
