using System.Data.Common;

namespace ServiceMind.ServiceDesk.MajorIncidents;

internal sealed class RecoveryWorker(RecoveryStore store,ILogger<RecoveryWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested)
        {
            try
            {
                for(var count=0;count<8 && !stoppingToken.IsCancellationRequested && store.AdvanceOne();count++) { }
            }
            catch(DbException error) when(!stoppingToken.IsCancellationRequested)
            {
                log.LogWarning("Recovery workflow storage unavailable ({Category}); retained work will be checked again.",error.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromMilliseconds(500),stoppingToken);
        }
    }
}
