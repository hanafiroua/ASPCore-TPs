namespace ASPCoreFirstApp.Models;

public class Rental
{
    public int Id { get; set; }

    // Le film est stocké dans la base du catalogue.
    public int MovieId { get; set; }

    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateTime RentedAt { get; set; }
}
