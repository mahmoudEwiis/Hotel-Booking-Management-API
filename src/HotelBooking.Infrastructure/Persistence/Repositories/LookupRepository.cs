using HotelBooking.Application.Lookups;
using HotelBooking.Domain.Entities;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence.Repositories;

public sealed class LookupRepository(ApplicationDbContext db) : ILookupRepository
{
    public async Task<IReadOnlyList<LookupDto>> ListAsync<T>(CancellationToken cancellationToken)
        where T : LookupEntity =>
        await db.Set<T>().OrderBy(l => l.Id).ProjectToType<LookupDto>().ToListAsync(cancellationToken);

    public Task<T?> FindAsync<T>(int id, CancellationToken cancellationToken) where T : LookupEntity =>
        db.Set<T>().SingleOrDefaultAsync(l => l.Id == id, cancellationToken);

    public Task<List<T>> FindManyAsync<T>(IEnumerable<int> ids, CancellationToken cancellationToken)
        where T : LookupEntity =>
        db.Set<T>().Where(l => ids.Contains(l.Id)).ToListAsync(cancellationToken);

    public void Add<T>(T lookup) where T : LookupEntity => db.Set<T>().Add(lookup);

    public void Remove<T>(T lookup) where T : LookupEntity => db.Set<T>().Remove(lookup);
}
