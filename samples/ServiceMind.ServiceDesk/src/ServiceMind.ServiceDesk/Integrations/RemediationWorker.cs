using System.Data.Common;
using System.Text.Json;
using Azure;

namespace ServiceMind.ServiceDesk.Integrations;

internal sealed class RemediationWorker(RemediationStore store,IRemediationProvider provider,ILogger<RemediationWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if(store.Claim() is { } work)
                {
                    RemediationResult? result=null;
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(20));
                    try
                    {
                        result=await provider.Find(work.Operation,timeout.Token);
                        if(result is null)
                        {
                            if(!store.AuthorizeDispatch(work))continue;
                            result=await provider.Apply(work.Operation,timeout.Token);
                        }
                    }
                    catch(Exception error) when(!stoppingToken.IsCancellationRequested&&error is HttpRequestException or OperationCanceledException or InvalidDataException or JsonException or RequestFailedException or Azure.Identity.AuthenticationFailedException)
                    {
                        log.LogWarning("Remediation provider response unavailable ({Category}). Operation will be reconciled.",error.GetType().Name);
                    }
                    store.Finish(work,result);
                    continue;
                }
            }
            catch(DbException error) when(!stoppingToken.IsCancellationRequested)
            {
                log.LogWarning("Remediation storage unavailable ({Category}). Retained operation will be checked again.",error.GetType().Name);
            }
            await Task.Delay(500,stoppingToken);
        }
    }
}
