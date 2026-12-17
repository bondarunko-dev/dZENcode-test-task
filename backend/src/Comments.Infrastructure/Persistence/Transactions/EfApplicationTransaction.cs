using Comments.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore.Storage;

namespace Comments.Infrastructure.Persistence.Transactions;

internal sealed class EfApplicationTransaction(
    IDbContextTransaction transaction) : IApplicationTransaction
{
    public Task CommitAsync(
        CancellationToken cancellationToken = default)
    {
        return transaction.CommitAsync(cancellationToken);
    }

    public Task RollbackAsync(
        CancellationToken cancellationToken = default)
    {
        return transaction.RollbackAsync(cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        return transaction.DisposeAsync();
    }
}
