using Admissions.Application.Interfaces;
using Admissions.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Repositories;

public class Repository<T> : IRepository<T> where T : class
{
    protected readonly AdmissionsDbContext _context;

    public Repository(AdmissionsDbContext context)
    {
        _context = context;
    }

    public virtual async Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
        await _context.Set<T>().FindAsync(new object[] { id }, ct);

    public virtual async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default) =>
        await _context.Set<T>().ToListAsync(ct);

    public virtual async Task AddAsync(T entity, CancellationToken ct = default) =>
        await _context.Set<T>().AddAsync(entity, ct);

    public virtual void Update(T entity) =>
        _context.Set<T>().Update(entity);

    public virtual void Delete(T entity) =>
        _context.Set<T>().Remove(entity);

    public virtual async Task<bool> SaveAllAsync(CancellationToken ct = default) =>
        await _context.SaveChangesAsync(ct) > 0;
}
