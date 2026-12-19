namespace Comments.Application.Abstractions.Caching;

public interface ICommentListCacheInvalidator
{
    Task InvalidateAsync();
}
