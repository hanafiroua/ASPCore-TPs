using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.ViewModels;

namespace ASPCoreFirstApp.Services;

public interface IRentalService
{
    Task<string?> RentAsync(int movieId, int customerId);
    Task<List<RentalHistoryItemVm>> GetRentalHistoryAsync(int customerId);
    Task<RentalHistoryItemVm?> GetRentalDetailsAsync(int id, int customerId);
    Task<List<RentalHistoryItemVm>> GetLastRentalsAsync(int customerId, int n);
    Task<List<MovieRentalCountVm>> GetMostRentedMoviesAsync(int top);
    Task<List<Movie>> GetNeverRentedMoviesAsync();
    Task<double> GetAverageRentalsPerCustomerAsync();
}
