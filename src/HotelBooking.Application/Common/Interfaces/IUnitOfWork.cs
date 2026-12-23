namespace HotelBooking.Application.Common.Interfaces;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Runs the action in one transaction and commits it. The action may run again after a deadlock or a lost
    /// connection, so it must load everything it needs itself.
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken);
}

public static class UnitOfWorkExtensions
{
    public static Task ExecuteInTransactionAsync(
        this IUnitOfWork unitOfWork, Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await action(ct);
            return true;
        }, cancellationToken);
}
