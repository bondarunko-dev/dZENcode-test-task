namespace Comments.Application.Abstractions.Persistence;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default);

    Task<IApplicationTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default);
}
