namespace ASPCoreFirstApp.ViewModels;

public class CustomerListItem
{
    public string Name { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Membership { get; set; }
    public int? DiscountPercent { get; set; }
}

public class CustomerIndexViewModel
{
    public List<CustomerListItem> Customers { get; set; } = new List<CustomerListItem>();
    public bool UseProjection { get; set; }
    public string IncludeSql { get; set; } = string.Empty;
    public string ProjectionSql { get; set; } = string.Empty;
}
