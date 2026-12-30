// Copyright (c) Lookup Foundation and Contributors
//
// Permission to use, copy, modify, and distribute this software in
// object code form for any purpose and without fee is hereby granted,
// provided that the above copyright notice appears in all copies and
// that both that copyright notice and the limited warranty and
// restricted rights notice below appear in all supporting
// documentation.
//
// THIS PROGRAM IS PROVIDED "AS IS" AND WITH ALL FAULTS.
// NO IMPLIED WARRANTY OF MERCHANTABILITY OR FITNESS FOR A PARTICULAR USE IS PROVIDED.
// THERE IS NO GUARANTEE THAT THE OPERATION OF THE PROGRAM WILL BE
// UNINTERRUPTED OR ERROR FREE.

namespace RevitLookup.Abstractions.Relationships;

/// <summary>
///     Converts identifiers to the 22 character form that IFC files use.
/// </summary>
public static class IfcGuid
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";
    private const int Length = 22;

    /// <summary>
    ///     Encodes the identifier.
    /// </summary>
    /// <param name="guid">The identifier to encode.</param>
    /// <returns>The IFC form of the identifier.</returns>
    [Pure]
    public static string Encode(Guid guid)
    {
        // The hexadecimal digits are one 128 bit number, written in base 64 with the first character holding two bits
        var digits = guid.ToString("N");
        var result = new char[Length];
        var value = 0;
        var bits = 4;
        var position = 0;

        foreach (var digit in digits)
        {
            value = (value << 4) | Convert.ToInt32(digit.ToString(), 16);
            bits += 4;
            if (bits >= 6)
            {
                bits -= 6;
                result[position++] = Alphabet[value >> bits];
                value &= (1 << bits) - 1;
            }
        }

        return new string(result);
    }

    /// <summary>
    ///     Determines whether the text is an identifier in the IFC form.
    /// </summary>
    /// <param name="value">The text to check.</param>
    /// <returns><see langword="true" /> when the text can identify an IFC object.</returns>
    [Pure]
    public static bool IsValid(string? value)
    {
        return value is { Length: Length } && value[0] is >= '0' and <= '3' && value.All(static character => Alphabet.IndexOf(character) >= 0);
    }
}
