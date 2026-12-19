using System.Data.Common;
using System.Text.Json;

namespace ServiceMind.ServiceDesk.Paging;

internal sealed class PagingWorker(PagingStore store,IPagingProvider provider,ILogger<PagingWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if(store.Claim() is { } work)
                {
                    if(!store.AuthorizeSend(work))continue;
                    PagingResult result;
                    try {result=await provider.Send(work.Delivery,stoppingToken);}
                    catch(Exception error) when(!stoppingToken.IsCancellationRequested&&error is HttpRequestException or OperationCanceledException or IOException or JsonException)
                    {
                        log.LogWarning("Paging response unavailable ({Category}); original event requires investigation.",error.GetType().Name);
                        result=new("uncertain","Paging response unavailable; inspect the provider using the original key.");
                    }
                    store.Finish(work,result);
                    continue;
                }
            }
            catch(DbException error) when(!stoppingToken.IsCancellationRequested)
            {
                log.LogWarning("Paging storage unavailable ({Category}); pending deliveries retained.",error.GetType().Name);
            }
            await Task.Delay(400,stoppingToken);
        }
    }
}
