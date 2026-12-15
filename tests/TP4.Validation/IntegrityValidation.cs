using ASPCoreFirstApp.Data;
using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

internal static class IntegrityValidation
{
    public static async Task RunAsync(ValidationDatabases databases, string output)
    {
        using var trace = new StreamWriter(Path.Combine(output, "13-concurrence-et-compensation.txt"));
        await using var identity = databases.Identity();
        await using var catalog = databases.Catalog();
        await using var rentals = databases.Rental();
        var firstCustomer = await CustomerIdAsync(HttpValidation.ClientEmail);
        var secondCustomer = await CustomerIdAsync(HttpValidation.OtherEmail);

        const int contestedMovie = 2;
        var barrier = new ReservationBarrier();
        await using var firstCatalog = databases.Catalog(barrier);
        await using var secondCatalog = databases.Catalog(barrier);
        await using var firstRental = databases.Rental();
        await using var secondRental = databases.Rental();
        var firstService = Rentals(firstCatalog, firstRental);
        var secondService = Rentals(secondCatalog, secondRental);
        var attempts = await Task.WhenAll(firstService.RentAsync(contestedMovie, firstCustomer),
            secondService.RentAsync(contestedMovie, secondCustomer));
        var successful = attempts.Count(error => error is null);
        var concurrentRentals = await rentals.Rentals.CountAsync(row => row.MovieId == contestedMovie);
        var contestedAvailable = await IsAvailableAsync(contestedMovie);
        Check(successful == 1 && barrier.Arrivals == 2 && barrier.Conflicts == 1 && concurrentRentals == 1 && !contestedAvailable &&
            attempts.Any(error => error?.Contains("modifié entre-temps") == true),
            $"Q10 | {barrier.Arrivals} écritures synchronisées après lecture ; {barrier.Conflicts} DbUpdateConcurrencyException ; " +
            $"{successful} succès, {concurrentRentals} location en base, IsAvailable={contestedAvailable}.");

        const int failedMovie = 3;
        var failingRentalWrite = new FailInsert<Rental>();
        await using var compensateCatalog = databases.Catalog();
        await using var compensateRental = databases.Rental(failingRentalWrite);
        var failedRental = await Rentals(compensateCatalog, compensateRental).RentAsync(failedMovie, firstCustomer);
        var availableAfterFailure = await IsAvailableAsync(failedMovie);
        var failedRentalCount = await rentals.Rentals.CountAsync(row => row.MovieId == failedMovie);
        Check(failingRentalWrite.Triggered && failedRental?.Contains("de nouveau disponible") == true &&
            availableAfterFailure && failedRentalCount == 0,
            $"Q10 | panne injectée à l’insertion Rental ; message « {failedRental} » ; {failedRentalCount} location(s) ; " +
            $"IsAvailable={availableAfterFailure}.");

        var failingCustomerWrite = new FailInsert<Customer>();
        var customerFailure = await RegisterWithFailureAsync(databases, null, failingCustomerWrite);
        Check(failingCustomerWrite.Triggered && !customerFailure.UserExists && !customerFailure.CustomerExists &&
            !customerFailure.Succeeded,
            $"Q8 | panne à l’écriture Customer : Identity={customerFailure.UserExists}, Customer={customerFailure.CustomerExists}, " +
            $"inscription réussie={customerFailure.Succeeded}.");

        var failingRoleWrite = new FailInsert<IdentityUserRole<string>>();
        var roleFailure = await RegisterWithFailureAsync(databases, failingRoleWrite, null);
        Check(failingRoleWrite.Triggered && !roleFailure.UserExists && !roleFailure.CustomerExists && !roleFailure.Succeeded,
            $"Q8 | panne à l’attribution du rôle après création Customer : Identity={roleFailure.UserExists}, " +
            $"Customer={roleFailure.CustomerExists}, inscription réussie={roleFailure.Succeeded}.");
        return;

        async Task<int> CustomerIdAsync(string email) => await identity.Users.Where(user => user.Email == email)
            .Select(user => user.CustomerId).SingleAsync() ?? throw new InvalidOperationException("Profil client manquant.");

        Task<bool> IsAvailableAsync(int movieId) => catalog.Movies.Where(movie => movie.Id == movieId)
            .Select(movie => movie.IsAvailable).SingleAsync();

        void Check(bool success, string observation)
        {
            trace.WriteLine(observation);
            ValidationTrace.Require(success, observation);
        }
    }

    private static RentalService Rentals(ApplicationDbContext catalog, RentalDbContext rentals) =>
        new(new MovieRepository(catalog), new RentalRepository<Rental>(rentals),
            new RentalRepository<Customer>(rentals), NullLogger<RentalService>.Instance);

    private static async Task<(bool Succeeded, bool UserExists, bool CustomerExists)> RegisterWithFailureAsync(
        ValidationDatabases databases, IInterceptor? identityError, IInterceptor? customerError)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddDbContext<AppIdentityDbContext>(options =>
        {
            options.UseSqlServer(databases.Connection("Identity"));
            if (identityError is not null)
            {
                options.AddInterceptors(identityError);
            }
        });
        services.AddDbContext<RentalDbContext>(options =>
        {
            options.UseSqlServer(databases.Connection("Rental"));
            if (customerError is not null)
            {
                options.AddInterceptors(customerError);
            }
        });
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<AppIdentityDbContext>();
        services.AddScoped<IGenericRepository<Customer>, RentalRepository<Customer>>();
        services.AddScoped<IGenericRepository<MembershipType>, RentalRepository<MembershipType>>();
        services.AddScoped<CustomerService>();
        services.AddScoped<IdentityRegistrationRepository>();
        services.AddScoped<RegistrationService>();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();

        var email = $"compensation.{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser { Email = email, UserName = email, City = "Tunis" };
        var result = await scope.ServiceProvider.GetRequiredService<RegistrationService>()
            .RegisterAsync(user, HttpValidation.NewPassword());
        await using var identity = databases.Identity();
        await using var rental = databases.Rental();
        return (result.Succeeded, await identity.Users.AnyAsync(row => row.Id == user.Id),
            await rental.Customers.AnyAsync(row => row.IdentityUserId == user.Id));
    }

    private sealed class FailInsert<TEntity> : SaveChangesInterceptor where TEntity : class
    {
        public bool Triggered { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Triggered && eventData.Context!.ChangeTracker.Entries<TEntity>().Any(entry => entry.State == EntityState.Added))
            {
                Triggered = true;
                throw new DbUpdateException($"Panne de test prévue à l’insertion de {typeof(TEntity).Name}.");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class ReservationBarrier : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;
        private int _conflicts;
        public int Arrivals => _arrivals;
        public int Conflicts => _conflicts;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _arrivals) == 2)
            {
                _bothReady.TrySetResult();
            }

            await _bothReady.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            return result;
        }

        public override ValueTask<InterceptionResult> ThrowingConcurrencyExceptionAsync(ConcurrencyExceptionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _conflicts);
            return base.ThrowingConcurrencyExceptionAsync(eventData, result, cancellationToken);
        }
    }
}
