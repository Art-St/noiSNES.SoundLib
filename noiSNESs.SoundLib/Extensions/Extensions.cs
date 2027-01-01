using System.Buffers.Binary;
using System.Text;

namespace noiSNESs.SoundLib.Extensions;

public static class Extensions
{
    public static bool IsNullOrWhiteSpace(this string? value)
    {
        if (value is null) return true;

        for (var i = 0; i < value.Length; i++)
        {
            if (!char.IsWhiteSpace(value[i])) return false;
        }

        return true;
    }

    public static bool IsNaN(this double d)
    {
        // A NaN will never equal itself so this is an
        // easy and efficient way to check for NaN.

#pragma warning disable CS1718
        return d != d;
#pragma warning restore CS1718
    }


    public static bool SequenceNotEquals<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> other) where T : IEquatable<T>?
    {
        return !span.SequenceEqual(other);
    }
    
    public static bool IsNotEmpty<T>(this ReadOnlySpan<T> item) where T : IEquatable<T>?
    {
        return !item.IsEmpty;
    }
}