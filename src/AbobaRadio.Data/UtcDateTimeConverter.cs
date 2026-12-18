using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AbobaRadio.Data;

/// <summary>
/// Stores timestamps as UTC and reads them back with <see cref="DateTimeKind.Utc"/>.
/// SQLite keeps <see cref="DateTime"/> as sortable ISO text, unlike <see cref="DateTimeOffset"/>.
/// </summary>
internal sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime(),
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
