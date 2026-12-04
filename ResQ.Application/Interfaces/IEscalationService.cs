namespace ResQ.Application.Interfaces;

// Checks for late incidents and alerts the right people (runs every minute in the background).
public interface IEscalationService
{
    Task<int> CheckAsync(); // returns how many alerts were sent
}
