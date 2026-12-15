using System.Linq.Expressions;
using ASPCoreFirstApp.Data;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Repositories;

public class GenericRepository<T> : IGenericRepository<T> where T : class
{
    private readonly DbContext _context;
    private readonly DbSet<T> _entities;

    public GenericRepository(ApplicationDbContext context) : this((DbContext)context)
    {
    }

    protected GenericRepository(DbContext context)
    {
        _context = context;
        _entities = context.Set<T>();
    }

    public Task<List<T>> GetAllAsync() => Query().ToListAsync();

    public Task<T?> GetByIdAsync(object id) => _entities.FindAsync(id).AsTask();

    public Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate) =>
        Query().Where(predicate).ToListAsync();

    public async Task AddAsync(T entity) => await _entities.AddAsync(entity);

    public void Update(T entity) => _entities.Update(entity);

    public void Remove(T entity) => _entities.Remove(entity);

    public IQueryable<T> Query() => _entities.AsNoTracking();

    public Task<int> SaveChangesAsync() => _context.SaveChangesAsync();
}
