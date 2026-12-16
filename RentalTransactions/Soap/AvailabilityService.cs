using CoreWCF;
using Grpc.Core;
using RentalCredits.Grpc;

namespace RentalTransactions.Soap;

public class AvailabilityService : IAvailabilityService
{
    private readonly CapacityService.CapacityServiceClient _client;

    public AvailabilityService(CapacityService.CapacityServiceClient client)
    {
        _client = client;
    }

    public async Task<long> GetAvailability(string resourceId)
    {
        try
        {
            var reply = await _client.GetRemainingAsync(
                new GetRemainingRequest { ResourceId = resourceId ?? "" },
                deadline: DateTime.UtcNow.AddSeconds(3));
            return reply.Remaining;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            throw new FaultException("Invalid resource ID");
        }
        catch (RpcException)
        {
            throw new FaultException("Credits service is unavailable");
        }
    }
}