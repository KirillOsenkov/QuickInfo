using System;
using System.Globalization;
using System.Numerics;

namespace QuickInfo
{
    public enum IntegerKind
    {
        Decimal,
        Hexadecimal
    }

    public class Integer : IStructureParser
    {
        public BigInteger Value { get; }
        public IntegerKind Kind { get; private set; }
        public int Int32 => (int)Value;
        public string OriginalText { get; set; }

        public Integer()
        {
        }

        public Integer(BigInteger i)
        {
            Value = i;
        }

        public int ForceHexadecimalValue()
        {
            TryForceHexadecimalValue(out int result);
            return result;
        }

        /// <summary>
        /// The hex digits of a hexadecimal integer as they were typed, without the "0x" prefix.
        /// </summary>
        private string HexDigits
        {
            get
            {
                var digits = OriginalText ?? Value.ToString("X");
                if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    digits = digits.Substring(2);
                }

                return digits;
            }
        }

        /// <summary>
        /// The value of the digits read as a non-negative number.
        /// Hex text with the high bit set (e.g. "F0") has the negative two's complement
        /// <see cref="Value"/> -16 and the unsigned value 240.
        /// For a decimal integer this is the same as <see cref="Value"/>.
        /// </summary>
        public BigInteger UnsignedValue
        {
            get
            {
                if (Kind == IntegerKind.Hexadecimal &&
                    Value < 0 &&
                    ("0" + HexDigits).TryParseHex(out BigInteger unsigned))
                {
                    return unsigned;
                }

                return Value;
            }
        }

        /// <summary>
        /// Interprets the original digits as an unsigned hexadecimal number.
        /// Hex text with the high bit set (e.g. "A7FB" or "F0") parses as a negative
        /// two's complement <see cref="Value"/>, so we re-parse the digits with a leading "0".
        /// A decimal like "92" is re-interpreted as hex 0x92.
        /// </summary>
        public bool TryForceHexadecimalValue(out int result)
        {
            string digits = Kind == IntegerKind.Hexadecimal
                ? HexDigits
                : Value.ToString(CultureInfo.InvariantCulture);

            return ("0" + digits).TryParseHex(out result);
        }

        public bool TryGetInt32(out int int32)
        {
            try
            {
                checked
                {
                    int32 = (int)Value;
                    return true;
                }
            }
            catch
            {
                int32 = 0;
                return false;
            }
        }

        public object TryParse(string query)
        {
            return TryParseInteger(query);
        }

        public static Integer TryParseInteger(string query)
        {
            var trimmed = query.Trim();

            BigInteger result = 0;
            if (BigInteger.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            {
                return new Integer(result)
                {
                    OriginalText = trimmed
                };
            }

            if (trimmed.TryParseHex(out result))
            {
                return new Integer(result)
                {
                    Kind = IntegerKind.Hexadecimal,
                    OriginalText = trimmed
                };
            }

            if (trimmed.Length > 2 && trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                string no0x = trimmed.Substring(2);
                if (no0x.TryParseHex(out result))
                {
                    return new Integer(result)
                    {
                        Kind = IntegerKind.Hexadecimal,
                        OriginalText = trimmed
                    };
                }
            }

            return null;
        }

        public override string ToString()
        {
            return Value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
