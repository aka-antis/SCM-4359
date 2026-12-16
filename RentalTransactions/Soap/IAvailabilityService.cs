using CoreWCF;

namespace RentalTransactions.Soap;

[ServiceContract(Namespace = "urn:rental")]
public interface IAvailabilityService
{
    [OperationContract(Action = "urn:rental/GetAvailability")]
    Task<long> GetAvailability(string resourceId);
}