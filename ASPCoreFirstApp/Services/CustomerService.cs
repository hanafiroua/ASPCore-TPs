using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using ASPCoreFirstApp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Services;

public sealed class CustomerService(IGenericRepository<Customer> customers,
    IGenericRepository<MembershipType> memberships)
{
    public async Task<CustomerIndexViewModel> GetIndexAsync(bool useProjection)
    {
        var ordered = customers.Query().OrderBy(customer => customer.Name).ThenBy(customer => customer.Id);
        var include = ordered.Include(customer => customer.MembershipType);
        var projection = ordered.Select(customer => new CustomerListItem
        {
            Name = customer.Name,
            Email = customer.Email,
            Membership = customer.MembershipType!.Name,
            DiscountPercent = customer.MembershipType.DiscountPercent
        });

        var list = useProjection
            ? await projection.ToListAsync()
            : (await include.ToListAsync()).Select(customer => new CustomerListItem
            {
                Name = customer.Name,
                Email = customer.Email,
                Membership = customer.MembershipType?.Name,
                DiscountPercent = customer.MembershipType?.DiscountPercent
            }).ToList();

        return new CustomerIndexViewModel
        {
            Customers = list,
            UseProjection = useProjection,
            IncludeSql = include.ToQueryString(),
            ProjectionSql = projection.ToQueryString()
        };
    }

    public Task<List<Customer>> GetCustomersAsync() => customers.Query().OrderBy(customer => customer.Id).ToListAsync();

    public Task<Customer?> GetByIdAsync(int id) => customers.GetByIdAsync(id);

    public Task<List<MembershipType>> GetMembershipsAsync() => memberships.Query()
        .OrderBy(membership => membership.Id).ToListAsync();

    public async Task<bool> CreateAsync(Customer customer)
    {
        if (!await memberships.Query().AnyAsync(membership => membership.Id == customer.MembershipTypeId))
        {
            return false;
        }

        customer.Name = customer.Name.Trim();
        customer.Email = customer.Email?.Trim();
        await customers.AddAsync(customer);
        await customers.SaveChangesAsync();
        return true;
    }

    internal async Task<int> CreateForAccountAsync(string userId, string email)
    {
        var customer = new Customer
        {
            Name = email.Length <= 100 ? email : email[..100],
            Email = email,
            MembershipTypeId = 1,
            IdentityUserId = userId
        };
        await customers.AddAsync(customer);
        await customers.SaveChangesAsync();
        return customer.Id;
    }

    internal Task<int> RemoveForAccountAsync(string userId) => customers.Query()
        .Where(customer => customer.IdentityUserId == userId && !customer.Rentals.Any())
        .ExecuteDeleteAsync();
}
