using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Lookups;

public interface ILookupRepository
{
    Task<IReadOnlyList<LookupDto>> ListAsync<T>(CancellationToken cancellationToken) where T : LookupEntity;
    Task<T?> FindAsync<T>(int id, CancellationToken cancellationToken) where T : LookupEntity;
    Task<List<T>> FindManyAsync<T>(IEnumerable<int> ids, CancellationToken cancellationToken) where T : LookupEntity;
    void Add<T>(T lookup) where T : LookupEntity;
    void Remove<T>(T lookup) where T : LookupEntity;
}
