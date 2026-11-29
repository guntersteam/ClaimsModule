namespace ClaimsModule.Application.Abstractions;

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default);

    Task<bool> TryAcquireTransactionLockAsync(string resource, TimeSpan timeout, CancellationToken cancellationToken = default);
}
