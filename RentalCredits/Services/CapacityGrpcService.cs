using Grpc.Core;
using RentalCredits.Grpc;
using RentalCredits.Store;

namespace RentalCredits.Services;

public class CapacityGrpcService : CapacityService.CapacityServiceBase
{
    private readonly CapacityStore _store;

    public CapacityGrpcService(CapacityStore store)
    {
        _store = store;
    }

    public override Task<CreditsReply> Reserve(ReserveRequest request, ServerCallContext context)
    {
        var remaining = _store.Reserve(request.RentalId, request.ResourceId, request.Credits);
        return Task.FromResult(new CreditsReply { Remaining = remaining });
    }
}