namespace RentalTransactions.Models
{
    public record Rental(string id, string resourceId, string renter, int quantity, int days, long credits, string status)
    {

    }
}
