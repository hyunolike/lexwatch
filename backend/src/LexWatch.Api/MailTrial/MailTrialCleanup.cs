namespace LexWatch.Api.MailTrial;

public sealed class MailTrialCleanup(MailTrialSessionStore store,IServiceScopeFactory scopes) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMinutes(1));
        while(await timer.WaitForNextTickAsync(stoppingToken))
            await SweepOnceAsync(stoppingToken);
    }
    public async Task SweepOnceAsync(CancellationToken stoppingToken)
    {
        store.Sweep();
        try {await using var scope=scopes.CreateAsyncScope();await scope.ServiceProvider.GetRequiredService<MailTrialQuota>().CleanupAsync(stoppingToken);}
        catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){return;}
        catch(Exception) { /* Only HMAC rows are involved; retry cleanup at the next tick without logging identity data. */ }
    }
}
