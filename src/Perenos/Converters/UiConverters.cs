using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Perenos.Core.Ipatool;
using Perenos.Services;

namespace Perenos.Converters;

public sealed class PngConverter : IValueConverter
{
    private readonly ConditionalWeakTable<byte[], Bitmap> _cache = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not byte[] bytes)
            return null;
        if (_cache.TryGetValue(bytes, out var cached))
            return cached;
        using var stream = new MemoryStream(bytes, writable: false);
        var bitmap = Bitmap.DecodeToWidth(stream, 96);
        _cache.Add(bytes, bitmap);
        return bitmap;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>App Store builds may have only an external ID, or share a marketing version.</summary>
public sealed class VersionLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not AppVersionInfo version) return "";
        var hasVersion = !string.IsNullOrWhiteSpace(version.DisplayVersion) && version.DisplayVersion != version.ExternalVersionId;
        var build = Loc.Format("Review_Build", version.ExternalVersionId);
        if (parameter is not "detail")
            return hasVersion ? Loc.Format("App_Version", version.DisplayVersion!) : build;

        var parts = new List<string>();
        if (hasVersion) parts.Add(build);
        if (!string.IsNullOrWhiteSpace(version.MinimumOsVersion)) parts.Add($"iOS {version.MinimumOsVersion}+");
        if (version.ReleaseDate is { } date)
            parts.Add(date.ToString("d", CultureInfo.GetCultureInfo(Loc.CultureName)));
        return string.Join("  ·  ", parts);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString();
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

