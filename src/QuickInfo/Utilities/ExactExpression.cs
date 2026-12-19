using System;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace QuickInfo
{
    /// <summary>
    /// A fraction of two integers in lowest terms. The denominator is positive.
    /// </summary>
    public sealed class Rational
    {
        public BigInteger Numerator { get; }
        public BigInteger Denominator { get; }

        public static readonly Rational Zero = new Rational(BigInteger.Zero, BigInteger.One);

        public Rational(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero)
            {
                throw new ArgumentOutOfRangeException(nameof(denominator));
            }

            if (denominator.Sign < 0)
            {
                numerator = -numerator;
                denominator = -denominator;
            }

            var divisor = BigInteger.GreatestCommonDivisor(numerator, denominator);
            if (!divisor.IsOne)
            {
                numerator /= divisor;
                denominator /= divisor;
            }

            Numerator = numerator;
            Denominator = denominator;
        }

        public Rational(BigInteger integer) : this(integer, BigInteger.One)
        {
        }

        public bool IsInteger => Denominator.IsOne;

        public int Sign => Numerator.Sign;

        public Rational Add(Rational other) =>
            new Rational(Numerator * other.Denominator + other.Numerator * Denominator, Denominator * other.Denominator);

        public Rational Subtract(Rational other) =>
            new Rational(Numerator * other.Denominator - other.Numerator * Denominator, Denominator * other.Denominator);

        public Rational Multiply(Rational other) =>
            new Rational(Numerator * other.Numerator, Denominator * other.Denominator);

        /// <summary>The divisor is not zero.</summary>
        public Rational Divide(Rational other) =>
            new Rational(Numerator * other.Denominator, Denominator * other.Numerator);

        public Rational Negate() => new Rational(-Numerator, Denominator);

        public Rational Abs() => Sign < 0 ? Negate() : this;

        public int CompareTo(Rational other) =>
            (Numerator * other.Denominator).CompareTo(other.Numerator * Denominator);

        /// <summary>
        /// Returns the decimal digits of the number if it has a finite number of them, at most
        /// <paramref name="maxDecimals"/> after the decimal point. Returns null otherwise: 1/3 has no such text.
        /// </summary>
        public string ToDecimalString(int maxDecimals)
        {
            if (IsInteger)
            {
                return Numerator.ToString(CultureInfo.InvariantCulture);
            }

            // A fraction in lowest terms has a finite decimal text only if its denominator is 2^a * 5^b.
            // The number of decimals is the larger of a and b.
            var remaining = Denominator;
            int twos = 0;
            int fives = 0;
            while (remaining.IsEven)
            {
                remaining >>= 1;
                twos++;
            }

            var five = new BigInteger(5);
            while ((remaining % five).IsZero)
            {
                remaining /= five;
                fives++;
            }

            int decimals = System.Math.Max(twos, fives);
            if (!remaining.IsOne || decimals > maxDecimals)
            {
                return null;
            }

            var scaled = BigInteger.Abs(Numerator) * BigInteger.Pow(10, decimals) / Denominator;
            var digits = scaled.ToString(CultureInfo.InvariantCulture).PadLeft(decimals + 1, '0');
            var sb = new StringBuilder();
            if (Sign < 0)
            {
                sb.Append('-');
            }

            sb.Append(digits, 0, digits.Length - decimals);
            sb.Append('.');
            sb.Append(digits, digits.Length - decimals, decimals);
            return sb.ToString();
        }

        public override string ToString()
        {
            if (IsInteger)
            {
                return Numerator.ToString(CultureInfo.InvariantCulture);
            }

            return Numerator.ToString(CultureInfo.InvariantCulture) + "/" + Denominator.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// The value of an arithmetic expression, calculated without rounding.
    /// </summary>
    public sealed class ExactResult
    {
        public Rational Value { get; set; }

        /// <summary>True if the expression has an operator with two operands, or a factorial.</summary>
        public bool HasOperator { get; set; }

        /// <summary>True if the expression has a number with a decimal point or an exponent, such as 0.5 or 1e3.</summary>
        public bool HasDecimalNumber { get; set; }

        /// <summary>True if the expression has a number with an exponent, such as 1e3.</summary>
        public bool HasExponentNumber { get; set; }

        /// <summary>The number of digits after the decimal point in the number with the most of them.</summary>
        public int MaxDecimals { get; set; }

        /// <summary>True if the expression has a hex number, such as 0xFF.</summary>
        public bool HasHexNumber { get; set; }

        /// <summary>True if the expression has a binary number, such as 0b1010.</summary>
        public bool HasBinaryNumber { get; set; }
    }

    /// <summary>
    /// Calculates expressions of numbers, parentheses and the operators + - * / % ^ &lt;&lt; &gt;&gt; ! with
    /// integers and fractions of any size. A double has 15 to 17 significant digits, so 2^64 and
    /// 0.1 + 0.2 are not exact when they are calculated with doubles.
    /// The bits of integers are combined with &amp; (and), | (or), xor and ~ (not).
    /// </summary>
    /// <remarks>
    /// The operators have the precedence of the GuiLabs.MathParser library, which calculates the
    /// expressions that this class cannot: -2^2 is 4, and 2^3^2 is 2^9. The operators for bits
    /// have the precedence of C: a shift is calculated before "and", then "xor", then "or".
    /// "^" is the power and not "xor". The web page separates several queries with "|",
    /// so there the operator is written as "or".
    /// Text that is not such an expression is not an error, the result is false.
    /// </remarks>
    public sealed class ExactExpression
    {
        // An intermediate result with more bits than this is not calculated: 9^9^9 has 1.2 billion bits.
        private const int MaxBits = 10000;

        private const int MaxFactorial = 1200;

        private readonly string text;
        private int position;
        private bool failed;
        private int depth;
        private readonly ExactResult result = new ExactResult();

        private ExactExpression(string text)
        {
            this.text = text;
        }

        public static bool TryEvaluate(string text, out ExactResult result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(text) || text.Length > 1024)
            {
                return false;
            }

            var expression = new ExactExpression(text);
            var value = expression.ParseOr();
            expression.SkipWhitespace();
            if (expression.failed || value == null || expression.position != text.Length)
            {
                return false;
            }

            expression.result.Value = value;
            result = expression.result;
            return true;
        }

        private Rational Fail()
        {
            failed = true;
            return null;
        }

        private void SkipWhitespace()
        {
            while (position < text.Length && char.IsWhiteSpace(text[position]))
            {
                position++;
            }
        }

        private char Peek()
        {
            SkipWhitespace();
            return position < text.Length ? text[position] : '\0';
        }

        private bool TryRead(string token)
        {
            SkipWhitespace();
            if (string.CompareOrdinal(text, position, token, 0, token.Length) == 0)
            {
                position += token.Length;
                return true;
            }

            return false;
        }

        private static bool IsTooLarge(Rational value)
        {
            return IsTooLarge(value.Numerator) || IsTooLarge(value.Denominator);
        }

        private static bool IsTooLarge(BigInteger value)
        {
            return GetBitCount(value) > MaxBits;
        }

        private static double GetBitCount(BigInteger value)
        {
            value = BigInteger.Abs(value);
            return value.IsZero ? 0 : BigInteger.Log(value, 2) + 1;
        }

        private Rational Checked(Rational value)
        {
            if (value == null || IsTooLarge(value))
            {
                return Fail();
            }

            return value;
        }

        /// <summary>
        /// Reads a word such as "xor" if it is at the current position and no letter or digit follows it.
        /// </summary>
        private bool TryReadWord(string word)
        {
            SkipWhitespace();
            int end = position + word.Length;
            if (end > text.Length ||
                string.Compare(text, position, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) != 0 ||
                (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_')))
            {
                return false;
            }

            position = end;
            return true;
        }

        private delegate BigInteger BitOperation(BigInteger left, BigInteger right);

        /// <summary>
        /// Reads operands that are separated by one operator for bits, written as a character or as a word.
        /// </summary>
        private Rational ParseBitOperation(Func<Rational> parseOperand, string symbol, string word, BitOperation operation)
        {
            var left = parseOperand();
            while (!failed)
            {
                // "|" and "&" once: "||" and "&&" are not operators of this class
                bool isSymbol = symbol != null && Peek() == symbol[0] && (position + 1 >= text.Length || text[position + 1] != symbol[0]);
                if (isSymbol)
                {
                    position++;
                }
                else if (!TryReadWord(word))
                {
                    break;
                }

                var right = parseOperand();
                if (failed || !left.IsInteger || !right.IsInteger)
                {
                    return Fail();
                }

                result.HasOperator = true;
                left = Checked(new Rational(operation(left.Numerator, right.Numerator)));
            }

            return left;
        }

        // or: xor (("|" | "or") xor)*
        private Rational ParseOr()
        {
            return ParseBitOperation(ParseXor, "|", "or", (left, right) => left | right);
        }

        // xor: and ("xor" and)*
        private Rational ParseXor()
        {
            return ParseBitOperation(ParseAnd, null, "xor", (left, right) => left ^ right);
        }

        // and: shift (("&" | "and") shift)*
        private Rational ParseAnd()
        {
            return ParseBitOperation(ParseShift, "&", "and", (left, right) => left & right);
        }

        // shift: additive (("<<" | ">>") additive)*
        private Rational ParseShift()
        {
            var left = ParseAdditive();
            while (!failed)
            {
                bool shiftLeft;
                if (TryRead("<<"))
                {
                    shiftLeft = true;
                }
                else if (TryRead(">>"))
                {
                    shiftLeft = false;
                }
                else
                {
                    break;
                }

                var right = ParseAdditive();
                if (failed || !left.IsInteger || !right.IsInteger || right.Sign < 0 || right.Numerator > MaxBits)
                {
                    return Fail();
                }

                result.HasOperator = true;
                int count = (int)right.Numerator;
                left = Checked(new Rational(shiftLeft ? left.Numerator << count : left.Numerator >> count));
            }

            return left;
        }

        // additive: term (("+" | "-") term)*
        private Rational ParseAdditive()
        {
            var left = ParseTerm();
            while (!failed)
            {
                char c = Peek();
                if (c != '+' && c != '-' && c != '\u2212')
                {
                    break;
                }

                position++;
                var right = ParseTerm();
                if (failed)
                {
                    return null;
                }

                result.HasOperator = true;
                left = Checked(c == '+' ? left.Add(right) : left.Subtract(right));
            }

            return left;
        }

        // term: power (("*" | "/" | "%") power)*
        private Rational ParseTerm()
        {
            var left = ParsePower();
            while (!failed)
            {
                char c = Peek();
                if (c == '\u00D7' || c == '\u00B7')
                {
                    c = '*';
                }
                else if (c == '\u00F7')
                {
                    c = '/';
                }

                if (c != '*' && c != '/' && c != '%')
                {
                    break;
                }

                position++;
                var right = ParsePower();
                if (failed)
                {
                    return null;
                }

                result.HasOperator = true;
                if (c == '*')
                {
                    left = Checked(left.Multiply(right));
                }
                else if (right.Sign == 0)
                {
                    return Fail();
                }
                else if (c == '/')
                {
                    left = Checked(left.Divide(right));
                }
                else if (left.IsInteger && right.IsInteger)
                {
                    left = new Rational(BigInteger.Remainder(left.Numerator, right.Numerator));
                }
                else
                {
                    return Fail();
                }
            }

            return left;
        }

        // power: unary ("^" power)?
        private Rational ParsePower()
        {
            var left = ParseUnary();
            if (failed || Peek() != '^')
            {
                return left;
            }

            position++;
            var right = ParsePower();
            if (failed || !right.IsInteger)
            {
                return Fail();
            }

            result.HasOperator = true;
            return Checked(Power(left, right.Numerator));
        }

        private Rational Power(Rational value, BigInteger exponent)
        {
            if (exponent.Sign < 0)
            {
                if (value.Sign == 0)
                {
                    return null;
                }

                value = new Rational(value.Denominator, value.Numerator);
                exponent = -exponent;
            }

            if (exponent.IsZero)
            {
                return new Rational(BigInteger.One);
            }

            // 1, 0 and -1 stay small for any exponent
            bool isUnit = BigInteger.Abs(value.Numerator) <= 1 && value.Denominator.IsOne;
            if (!isUnit)
            {
                if (exponent > MaxBits)
                {
                    return null;
                }

                double bits = System.Math.Max(GetBitCount(value.Numerator), GetBitCount(value.Denominator)) * (int)exponent;
                if (bits > MaxBits + 64)
                {
                    return null;
                }
            }
            else if (exponent > int.MaxValue)
            {
                // only whether the exponent is even matters
                exponent = exponent.IsEven ? 2 : 1;
            }

            int power = (int)exponent;
            return new Rational(BigInteger.Pow(value.Numerator, power), BigInteger.Pow(value.Denominator, power));
        }

        // unary: ("-" | "+") unary | postfix
        private Rational ParseUnary()
        {
            char c = Peek();
            if (c == '-' || c == '+' || c == '\u2212')
            {
                if (++depth > 64)
                {
                    return Fail();
                }

                position++;
                var operand = ParseUnary();
                depth--;
                if (failed)
                {
                    return null;
                }

                return c == '+' ? operand : operand.Negate();
            }

            // "~" or "not": every bit of an integer is changed, which is -x - 1
            if (c == '~' || ((c == 'n' || c == 'N') && TryReadWord("not")))
            {
                if (++depth > 64)
                {
                    return Fail();
                }

                if (c == '~')
                {
                    position++;
                }

                var operand = ParseUnary();
                depth--;
                if (failed || !operand.IsInteger)
                {
                    return Fail();
                }

                result.HasOperator = true;
                return new Rational(-operand.Numerator - 1);
            }

            return ParsePostfix();
        }

        // postfix: primary "!"*
        private Rational ParsePostfix()
        {
            var value = ParsePrimary();
            while (!failed && Peek() == '!')
            {
                position++;
                if (!value.IsInteger || value.Sign < 0 || value.Numerator > MaxFactorial)
                {
                    return Fail();
                }

                result.HasOperator = true;
                var factorial = BigInteger.One;
                for (int i = 2; i <= (int)value.Numerator; i++)
                {
                    factorial *= i;
                }

                value = Checked(new Rational(factorial));
            }

            return value;
        }

        // primary: number | "(" shift ")"
        private Rational ParsePrimary()
        {
            char c = Peek();
            if (c == '(')
            {
                if (++depth > 64)
                {
                    return Fail();
                }

                position++;
                var value = ParseOr();
                depth--;
                if (failed || Peek() != ')')
                {
                    return Fail();
                }

                position++;
                return value;
            }

            if ((c >= '0' && c <= '9') || c == '.')
            {
                return ParseNumber();
            }

            return Fail();
        }

        private Rational ParseNumber()
        {
            int start = position;

            if (text[position] == '0' && position + 1 < text.Length && (text[position + 1] == 'x' || text[position + 1] == 'X'))
            {
                position += 2;
                int digitsStart = position;
                while (position < text.Length && text[position].IsHexOrDecimalChar())
                {
                    position++;
                }

                if (position == digitsStart || EndsInsideWord() ||
                    !("0" + text.Substring(digitsStart, position - digitsStart)).TryParseHex(out BigInteger hex))
                {
                    return Fail();
                }

                result.HasHexNumber = true;
                return Checked(new Rational(hex));
            }

            if (text[position] == '0' && position + 1 < text.Length && (text[position + 1] == 'b' || text[position + 1] == 'B'))
            {
                position += 2;
                while (position < text.Length && (text[position] == '0' || text[position] == '1'))
                {
                    position++;
                }

                if (EndsInsideWord() || !Integer.TryParseBinary(text.Substring(start, position - start), out BigInteger binary))
                {
                    return Fail();
                }

                result.HasBinaryNumber = true;
                return Checked(new Rational(binary));
            }

            while (position < text.Length && text[position] >= '0' && text[position] <= '9')
            {
                position++;
            }

            int integerEnd = position;
            int decimals = 0;
            if (position < text.Length && text[position] == '.')
            {
                position++;
                int decimalsStart = position;
                while (position < text.Length && text[position] >= '0' && text[position] <= '9')
                {
                    position++;
                }

                decimals = position - decimalsStart;
                if (decimals == 0 && integerEnd == start)
                {
                    // a decimal point without a digit
                    return Fail();
                }

                result.HasDecimalNumber = true;
            }

            int mantissaEnd = position;
            int exponent = 0;
            if (position < text.Length && (text[position] == 'e' || text[position] == 'E'))
            {
                int exponentStart = position + 1;
                int exponentEnd = exponentStart;
                if (exponentEnd < text.Length && (text[exponentEnd] == '+' || text[exponentEnd] == '-'))
                {
                    exponentEnd++;
                }

                int exponentDigits = exponentEnd;
                while (exponentEnd < text.Length && text[exponentEnd] >= '0' && text[exponentEnd] <= '9')
                {
                    exponentEnd++;
                }

                if (exponentEnd == exponentDigits ||
                    exponentEnd - exponentDigits > 4 ||
                    !int.TryParse(text.Substring(exponentStart, exponentEnd - exponentStart), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
                {
                    return Fail();
                }

                position = exponentEnd;
                result.HasDecimalNumber = true;
                result.HasExponentNumber = true;
            }

            if (EndsInsideWord() || mantissaEnd - start > 400)
            {
                return Fail();
            }

            var digits = text.Substring(start, integerEnd - start);
            if (decimals > 0)
            {
                digits += text.Substring(integerEnd + 1, decimals);
            }

            if (!BigInteger.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out BigInteger mantissa))
            {
                return Fail();
            }

            // digits * 10^(exponent - decimals)
            int scale = exponent - decimals;
            result.MaxDecimals = System.Math.Max(result.MaxDecimals, System.Math.Max(0, -scale));
            var value = scale >= 0
                ? new Rational(mantissa * BigInteger.Pow(10, scale))
                : new Rational(mantissa, BigInteger.Pow(10, -scale));
            return Checked(value);
        }

        /// <summary>
        /// True if a letter or a digit follows the number that was just read, as in "12abc" or "0x1G".
        /// </summary>
        private bool EndsInsideWord()
        {
            return position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] == '_' || text[position] == '.');
        }
    }
}
