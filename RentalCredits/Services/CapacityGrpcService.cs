using Grpc.Core;
using RentalCredits.Grpc;
using RentalCredits.Store;

namespace RentalCredits.Services;

public class CapacityGrpcService : CapacityService.CapacityServiceBase
{
    private readonly CapacityStore _store;
    private readonly IConfiguration _config;                                // 1. NEW: under your _store line

    public CapacityGrpcService(CapacityStore store, IConfiguration config)
    {
        _store = store;
        _config = config;
    }
    public override Task<ResetReply> Reset(ResetRequest request, ServerCallContext context)  // 3. NEW method
    {
        _store.Reset(_config.GetValue<int>("assignmentNumber"), _config.GetValue<long>("initialCapacity"));
        return Task.FromResult(new ResetReply());
    }

    public override Task<CreditsReply> Reserve(ReserveRequest request, ServerCallContext context)
    {
        try
        {
            var remaining = _store.Reserve(request.RentalId, request.ResourceId, request.Credits);
            return Task.FromResult(new CreditsReply { Remaining = remaining });
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Credits must be greater than 0"));
        }
        catch (KeyNotFoundException)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Resource not found"));
        }
        catch (InvalidOperationException)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, "Not enough credits or rental already exists"));
        }
    }

    public override Task<CreditsReply> Release(ReleaseRequest request, ServerCallContext context)
    {
        try
        {
            var remaining = _store.Release(request.RentalId);
            return Task.FromResult(new CreditsReply { Remaining = remaining });
        }
        catch (KeyNotFoundException)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Rental not found"));
        }
        catch (InvalidOperationException)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, "Rental was already released"));
        }
    }

    public override Task<CreditsReply> Adjust(AdjustRequest request, ServerCallContext context)
    {
        try
        {
            var remaining = _store.Adjust(request.RentalId, request.ResourceId, request.Credits);
            return Task.FromResult(new CreditsReply { Remaining = remaining });
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Credits must be greater than 0"));
        }
        catch (KeyNotFoundException)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Rental or resource not found"));
        }
        catch (InvalidOperationException)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, "Not enough credits or rental was already released"));
        }
    }

    public override Task<CreditsReply> GetRemaining(GetRemainingRequest request, ServerCallContext context)
    {
        try
        {
            var remaining = _store.GetRemaining(request.ResourceId);
            return Task.FromResult(new CreditsReply { Remaining = remaining });
        }
        catch (KeyNotFoundException)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Resource not found"));
        }
    }

}