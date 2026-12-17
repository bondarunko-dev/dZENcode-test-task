using Comments.Application.Abstractions.Persistence;
using Comments.Infrastructure.Persistence.Transactions;

namespace Comments.Infrastructure.Persistence;

public sealed class EfUnitOfWork(
    CommentsDbContext dbContext) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IApplicationTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        var transaction =
            await dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        return new EfApplicationTransaction(transaction);
    }
}
