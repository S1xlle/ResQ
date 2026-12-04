using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ResQ.Application.Interfaces;

namespace ResQ.Infrastructure.Ai;

// A waiting line: after a citizen submits an incident, its id goes here.
// The citizen gets the answer at once; the AI analysis runs a moment later in the background.
public class AnalysisQueue : IAnalysisQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>();
    public void Enqueue(int incidentId) => _channel.Writer.TryWrite(incidentId);
    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

// The worker that takes incidents from the line and analyzes them.
public class AnalysisWorker : BackgroundService
{
    private readonly AnalysisQueue _queue;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<AnalysisWorker> _logger;

    public AnalysisWorker(AnalysisQueue queue, IServiceScopeFactory scopes, ILogger<AnalysisWorker> logger)
    {
        _queue = queue;
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var incidentId in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var ai = scope.ServiceProvider.GetRequiredService<IAiService>();
                await ai.AnalyzeIncidentAsync(incidentId);
                var after = scope.ServiceProvider.GetService<IIncidentEvents>();
                if (after is not null) await after.AnalysisFinishedAsync(incidentId);
            }
            catch (Exception ex)
            {
                // Never crash the app because of the AI. The incident is already saved.
                _logger.LogError(ex, "Automatic AI analysis failed for incident {IncidentId}.", incidentId);
            }
        }
    }
}
