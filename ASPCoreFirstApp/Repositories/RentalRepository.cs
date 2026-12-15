using ASPCoreFirstApp.Data;

namespace ASPCoreFirstApp.Repositories;

public sealed class RentalRepository<T>(RentalDbContext context) : GenericRepository<T>(context)
    where T : class;
