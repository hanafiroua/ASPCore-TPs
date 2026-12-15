using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using ASPCoreFirstApp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Services;

public sealed class CustomerService(IGenericRepository<Customer> customers,
    IGenericRepository<MembershipType> memberships, ILogger<CustomerService> logger)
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

    public async Task<List<Customer>?> GetRentalCustomersAsync()
    {
        try
        {
            return await customers.Query().OrderBy(customer => customer.Name).ThenBy(customer => customer.Id).ToListAsync();
        }
        catch (Exception exception) when (DatabaseFailure.IsDatabaseFailure(exception))
        {
            logger.LogWarning(exception, "Impossible de charger les clients pour la location.");
            return null;
        }
    }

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
}
