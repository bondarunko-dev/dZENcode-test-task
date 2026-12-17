namespace Comments.Domain.Enums;

public enum AttachmentStatus : byte
{
    Pending = 0,
    Processing = 1,
    Ready = 2,
    Failed = 3,
    RetryableFailed = 4
}
