using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Lookups;

public interface ILookupService
{
    Task<IReadOnlyList<LookupDto>> ListAsync<T>(CancellationToken cancellationToken) where T : LookupEntity;
    Task<LookupDto> CreateAsync<T>(T lookup, CancellationToken cancellationToken) where T : LookupEntity;
    Task<LookupDto> RenameAsync<T>(int id, string name, CancellationToken cancellationToken) where T : LookupEntity;
    Task DeleteAsync<T>(int id, CancellationToken cancellationToken) where T : LookupEntity;
}

public sealed class LookupService(ILookupRepository lookups, IUnitOfWork unitOfWork) : ILookupService
{
    public Task<IReadOnlyList<LookupDto>> ListAsync<T>(CancellationToken cancellationToken) where T : LookupEntity =>
        lookups.ListAsync<T>(cancellationToken);

    public async Task<LookupDto> CreateAsync<T>(T lookup, CancellationToken cancellationToken) where T : LookupEntity
    {
        lookup.Name = lookup.Name.Trim();
        lookups.Add(lookup);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new LookupDto(lookup.Id, lookup.Name);
    }

    public async Task<LookupDto> RenameAsync<T>(int id, string name, CancellationToken cancellationToken)
        where T : LookupEntity
    {
        var lookup = await GetAsync<T>(id, cancellationToken);
        lookup.Name = name.Trim();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new LookupDto(lookup.Id, lookup.Name);
    }

    public async Task DeleteAsync<T>(int id, CancellationToken cancellationToken) where T : LookupEntity
    {
        lookups.Remove(await GetAsync<T>(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<T> GetAsync<T>(int id, CancellationToken cancellationToken) where T : LookupEntity =>
        await lookups.FindAsync<T>(id, cancellationToken) ?? throw new NotFoundException("Record not found");
}
