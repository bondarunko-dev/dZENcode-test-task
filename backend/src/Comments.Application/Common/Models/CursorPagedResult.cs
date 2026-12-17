namespace Comments.Application.Common.Models;

public sealed record CursorPagedResult<T, TCursor>(
    IReadOnlyList<T> Items,
    bool HasMore,
    TCursor? NextCursor)
    where TCursor : class;
