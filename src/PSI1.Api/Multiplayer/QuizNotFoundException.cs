using Microsoft.AspNetCore.SignalR;

namespace PSI1.Api.Multiplayer;

// Thrown when a lobby is created for a quiz that doesn't exist or the user can't see.
// It inherits HubException, so SignalR sends this message to the player.
public class QuizNotFoundException : HubException
{
    public QuizNotFoundException() : base("Quiz not found.")
    {
    }
}
