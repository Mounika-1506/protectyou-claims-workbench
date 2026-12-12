using System.Threading.Channels;
using Claims.Api.Domain;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Messaging;

public record RepairerEnvelope(string ClaimNumber, string RepairerName, string Body);

/// The seam to the partner system. Swap the implementation without touching the worker.
public interface IRepairerGateway
{
    Task SendAsync(RepairerEnvelope message, CancellationToken ct);
}

/// Stand-in for the real partner API. Slow, and fails when the body contains "[fail]",
/// so the Pending -> Failed path can be demonstrated.
public class SimulatedRepairerGateway : IRepairerGateway
{
    public async Task SendAsync(RepairerEnvelope message, CancellationToken ct)
    {
        await Task.Delay(1500, ct);
        if (message.Body.Contains("[fail]", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Repairer service unavailable (simulated).");
    }
}

/// The database row is the source of truth; the channel is only a wake-up signal.
/// On startup every Pending row is re-queued, so a restart loses nothing.
public class RepairerMessageWorker(
    IServiceScopeFactory scopes,
    Channel<int> channel,
    IRepairerGateway gateway,
    ILogger<RepairerMessageWorker> log) : BackgroundService
{
    private const int MaxAttempts = 3;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
            var pending = await db.RepairerMessages
                .Where(m => m.Status == MessageStatus.Pending).Select(m => m.Id).ToListAsync(stop);
            foreach (var id in pending) channel.Writer.TryWrite(id);
        }

        await foreach (var id in channel.Reader.ReadAllAsync(stop))
        {
            try { await ProcessAsync(id, stop); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Unexpected error processing repairer message {Id}", id);
            }
        }
    }

    private async Task ProcessAsync(int id, CancellationToken stop)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();

        var msg = await db.RepairerMessages.FirstOrDefaultAsync(m => m.Id == id, stop);
        if (msg is null || msg.Status != MessageStatus.Pending) return;

        var claimNumber = await db.Claims.Where(c => c.Id == msg.ClaimId)
            .Select(c => c.ClaimNumber).FirstAsync(stop);

        var retryAfter = TimeSpan.Zero;
        try
        {
            await gateway.SendAsync(new RepairerEnvelope(claimNumber, msg.RepairerName, msg.Body), stop);
            msg.Attempts++;
            msg.Status = MessageStatus.Sent;
            msg.SentAt = DateTime.UtcNow;
            msg.LastError = null;
            AddEvent(db, msg, $"Message to {msg.RepairerName} delivered.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            msg.Attempts++;
            msg.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
            if (msg.Attempts >= MaxAttempts)
            {
                msg.Status = MessageStatus.Failed;
                AddEvent(db, msg, $"Message to {msg.RepairerName} failed after {msg.Attempts} attempts.");
            }
            else
            {
                retryAfter = TimeSpan.FromSeconds(2 * msg.Attempts); // linear backoff
            }
        }

        await db.SaveChangesAsync(stop);

        if (retryAfter > TimeSpan.Zero)
            _ = Task.Delay(retryAfter, stop).ContinueWith(
                t => { if (!t.IsCanceled) channel.Writer.TryWrite(id); }, TaskScheduler.Default);
    }

    private static void AddEvent(ClaimsDbContext db, RepairerMessage msg, string text) =>
        db.ClaimEvents.Add(new ClaimEvent
        {
            ClaimId = msg.ClaimId,
            Type = ClaimEventType.RepairerMessage,
            Text = text,
            ActorName = "System",
            CreatedAt = DateTime.UtcNow,
        });
}