using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Comments.Infrastructure.Persistence.Converters;

public sealed class UtcDateTimeConverter
    : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            value => EnsureUtc(value),
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
    {
    }

    private static DateTime EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new InvalidOperationException(
                "Only UTC date and time values can be persisted.");
        }

        return value;
    }
}
