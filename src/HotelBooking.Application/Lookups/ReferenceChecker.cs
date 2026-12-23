using FluentValidation;
using FluentValidation.Results;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Lookups;

/// <summary>Checks the lookup ids sent in a request and reports all the unknown ones together.</summary>
public sealed class ReferenceChecker(ILookupRepository lookups)
{
    private readonly List<ValidationFailure> _failures = [];

    public async Task RequireAsync<T>(int id, string field, string label, CancellationToken cancellationToken)
        where T : LookupEntity
    {
        if (await lookups.FindAsync<T>(id, cancellationToken) is null)
        {
            _failures.Add(new ValidationFailure(field, $"{label} does not exist"));
        }
    }

    public async Task<List<T>> RequireManyAsync<T>(
        IReadOnlyList<int> ids, string field, string label, CancellationToken cancellationToken)
        where T : LookupEntity
    {
        var found = await lookups.FindManyAsync<T>(ids, cancellationToken);
        var missing = ids.Except(found.Select(l => l.Id)).ToList();
        if (missing.Count > 0)
        {
            _failures.Add(new ValidationFailure(field, $"{label} do not exist: {string.Join(", ", missing)}"));
        }
        return found;
    }

    public void ThrowIfInvalid()
    {
        if (_failures.Count > 0)
        {
            throw new ValidationException(_failures);
        }
    }
}

public static class AmenityListExtensions
{
    /// <summary>Adds and removes only what differs, so unchanged links are left alone in the database.</summary>
    public static void ReplaceWith(this List<Amenity> current, IReadOnlyCollection<Amenity> wanted)
    {
        current.RemoveAll(amenity => !wanted.Contains(amenity));
        current.AddRange(wanted.Except(current).ToList());
    }
}
