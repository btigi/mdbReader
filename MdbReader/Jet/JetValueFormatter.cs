using System.Globalization;
using System.Text;

namespace MdbReader.Jet;

internal static class JetValueFormatter
{
    private static readonly int[] NonLeapYearDayOffsets = [0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334, 365];

    private static readonly int[] LeapYearDayOffsets = [0, 31, 60, 91, 121, 152, 182, 213, 244, 274, 305, 335, 366];

    public static string? FormatValue(
        JetDatabase database,
        JetColumn column,
        ReadOnlySpan<byte> page,
        JetField field)
    {
        if (field.IsNull)
        {
            return null;
        }

        var start = field.Start;

        return column.Type switch
        {
            JetColumnType.Byte => JetBinary.GetByte(page, start).ToString(CultureInfo.InvariantCulture),
            JetColumnType.Int => ((short)JetBinary.GetUInt16(page, start)).ToString(CultureInfo.InvariantCulture),
            JetColumnType.Long => JetBinary.GetInt32(page, start).ToString(CultureInfo.InvariantCulture),
            JetColumnType.Float => JetBinary.GetSingle(page, start).ToString("G9", CultureInfo.InvariantCulture),
            JetColumnType.Double => JetBinary.GetDouble(page, start).ToString("G17", CultureInfo.InvariantCulture),
            JetColumnType.DateTime => FormatDateTime(JetBinary.GetDouble(page, start)),
            JetColumnType.Text => database.DecodeText(page, start, field.Size),
            JetColumnType.Binary => FormatBinary(page, start, field.Size),
            JetColumnType.Memo => database.ReadMemo(page, start, field.Size),
            JetColumnType.Ole => database.ReadLongBinary(page, start, field.Size),
            JetColumnType.Money => FormatMoney(page, start),
            JetColumnType.RepId => FormatGuid(page, start),
            JetColumnType.Numeric => FormatNumeric(page, start, column.Scale),
            _ => $"<type 0x{(byte)column.Type:X2}>",
        };
    }

    private static string FormatBinary(ReadOnlySpan<byte> buffer, int start, int size)
    {
        if (size <= 0)
        {
            return string.Empty;
        }

        return Convert.ToHexString(buffer.Slice(start, size));
    }

    private static string FormatGuid(ReadOnlySpan<byte> buffer, int start) =>
        $"{{{buffer[start + 3]:X2}{buffer[start + 2]:X2}{buffer[start + 1]:X2}{buffer[start]:X2}-" +
        $"{buffer[start + 5]:X2}{buffer[start + 4]:X2}-" +
        $"{buffer[start + 7]:X2}{buffer[start + 6]:X2}-" +
        $"{buffer[start + 8]:X2}{buffer[start + 9]:X2}-" +
        $"{buffer[start + 10]:X2}{buffer[start + 11]:X2}{buffer[start + 12]:X2}{buffer[start + 13]:X2}{buffer[start + 14]:X2}{buffer[start + 15]:X2}}}";

    private static string FormatDateTime(double serialDate)
    {
        if (serialDate is < 0 or > 1e6)
        {
            return serialDate.ToString(CultureInfo.InvariantCulture);
        }

        var day = (long)serialDate;
        var time = (long)((serialDate - day) * 86400.0 + 0.5);
        var hour = time / 3600;
        var minute = (time / 60) % 60;
        var second = time % 60;

        day += 693593;
        var year = 1L;
        var quotient = day / 146097;
        year += 400 * quotient;
        day -= quotient * 146097;

        quotient = day / 36524;
        if (quotient > 3)
        {
            quotient = 3;
        }

        year += 100 * quotient;
        day -= quotient * 36524;

        quotient = day / 1461;
        year += 4 * quotient;
        day -= quotient * 1461;

        quotient = day / 365;
        if (quotient > 3)
        {
            quotient = 3;
        }

        year += quotient;
        day -= quotient * 365;

        var dayOffsets = year % 4 == 0 && (year % 100 != 0 || year % 400 == 0)
            ? LeapYearDayOffsets
            : NonLeapYearDayOffsets;

        var month = 0;
        while (month < 12 && day >= dayOffsets[month + 1])
        {
            month++;
        }

        var dayOfMonth = day - dayOffsets[month] + 1;
        return new DateTime(
                (int)year,
                month + 1,
                (int)dayOfMonth,
                (int)hour,
                (int)minute,
                (int)second,
                DateTimeKind.Unspecified)
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    private static string FormatMoney(ReadOnlySpan<byte> buffer, int start)
    {
        Span<byte> bytes = stackalloc byte[8];
        buffer.Slice(start, 8).CopyTo(bytes);

        var isNegative = (bytes[7] & 0x80) != 0;
        if (isNegative)
        {
            for (var index = 0; index < 8; index++)
            {
                bytes[index] = (byte)~bytes[index];
            }

            for (var index = 0; index < 8; index++)
            {
                bytes[index]++;
                if (bytes[index] != 0)
                {
                    break;
                }
            }
        }

        decimal value = 0;
        decimal multiplier = 1;
        for (var index = 0; index < 8; index++)
        {
            value += bytes[index] * multiplier;
            multiplier *= 256;
        }

        value /= 10000m;
        if (isNegative)
        {
            value = -value;
        }

        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static string FormatNumeric(ReadOnlySpan<byte> buffer, int start, int scale)
    {
        Span<byte> bytes = stackalloc byte[16];
        buffer.Slice(start, Math.Min(16, buffer.Length - start)).CopyTo(bytes);

        var isNegative = (bytes[15] & 0x80) != 0;
        if (isNegative)
        {
            for (var index = 0; index < 16; index++)
            {
                bytes[index] = (byte)~bytes[index];
            }

            for (var index = 0; index < 16; index++)
            {
                bytes[index]++;
                if (bytes[index] != 0)
                {
                    break;
                }
            }
        }

        var digits = new StringBuilder();
        for (var pass = 0; pass < 16; pass++)
        {
            var carry = 0;
            for (var index = 15; index >= 0; index--)
            {
                var value = bytes[index] * 10 + carry;
                bytes[index] = (byte)(value % 256);
                carry = value / 256;
            }

            digits.Insert(0, (char)('0' + carry));
        }

        var text = digits.ToString().TrimStart('0');
        if (text.Length == 0)
        {
            text = "0";
        }

        if (scale > 0 && text.Length <= scale)
        {
            text = text.PadLeft(scale + 1, '0');
        }

        if (scale > 0)
        {
            text = text.Insert(text.Length - scale, ".");
        }

        if (isNegative)
        {
            text = "-" + text;
        }

        return text;
    }
}
