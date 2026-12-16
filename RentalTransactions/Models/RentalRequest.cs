namespace RentalTransactions.Models
{
    public record RentalRequest(string resourceId, string renter, int quantity, int days)
    {
       
    }
}
