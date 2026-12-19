using System.Collections.Generic;
using System.Numerics;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("Factors", Order = 30)]
    public class Factor : IProcessor
    {
        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(("2520", "Factor integers (< 2^64)"));
            }

            var integer = query.TryGetStructure<Integer>();
            if (integer != null &&
                integer.Kind != IntegerKind.Hexadecimal &&
                integer.Value > 0 &&
                integer.Value <= ulong.MaxValue)
            {
                return GetResult((ulong)integer.Value);
            }

            return null;
        }

        private string GetResult(ulong number)
        {
            // 2 and 3 are prime numbers; 1 is neither prime nor composite.
            if (number < 2)
            {
                return null;
            }

            var factors = GetFactors(number);
            if (factors.Count == 1)
            {
                return "Prime number.";
            }

            return "Factors: " + string.Join(" ", factors);
        }

        /// <summary>
        /// Returns the prime factors of a number in ascending order. A prime number has one factor, itself.
        /// </summary>
        public static List<ulong> GetFactors(ulong number)
        {
            var factors = new List<ulong>();
            if (number < 2)
            {
                return factors;
            }

            // Small factors are found by division. What is left has no factor below the limit.
            const ulong limit = 1000;
            for (ulong divisor = 2; divisor < limit && divisor * divisor <= number; divisor += divisor == 2 ? 1UL : 2UL)
            {
                while (number % divisor == 0)
                {
                    factors.Add(divisor);
                    number /= divisor;
                }
            }

            if (number > 1)
            {
                AddLargeFactors(number, factors);
            }

            factors.Sort();
            return factors;
        }

        private static void AddLargeFactors(ulong number, List<ulong> factors)
        {
            if (IsPrime(number))
            {
                factors.Add(number);
                return;
            }

            ulong divisor = FindDivisor(number);
            AddLargeFactors(divisor, factors);
            AddLargeFactors(number / divisor, factors);
        }

        // With these bases the Miller-Rabin test has no false result for any number below 2^64.
        private static readonly ulong[] millerRabinBases = { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37 };

        /// <summary>
        /// The Miller-Rabin primality test, see https://en.wikipedia.org/wiki/Miller-Rabin_primality_test.
        /// </summary>
        public static bool IsPrime(ulong number)
        {
            if (number < 2)
            {
                return false;
            }

            foreach (var prime in millerRabinBases)
            {
                if (number == prime)
                {
                    return true;
                }

                if (number % prime == 0)
                {
                    return false;
                }
            }

            // number - 1 = d * 2^r, d is odd
            ulong d = number - 1;
            int r = 0;
            while ((d & 1) == 0)
            {
                d >>= 1;
                r++;
            }

            foreach (var a in millerRabinBases)
            {
                ulong x = PowMod(a, d, number);
                if (x == 1 || x == number - 1)
                {
                    continue;
                }

                bool isComposite = true;
                for (int i = 1; i < r; i++)
                {
                    x = MulMod(x, x, number);
                    if (x == number - 1)
                    {
                        isComposite = false;
                        break;
                    }
                }

                if (isComposite)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Returns a divisor of a composite odd number, other than 1 and the number itself.
        /// Pollard's rho algorithm, see https://en.wikipedia.org/wiki/Pollard%27s_rho_algorithm.
        /// </summary>
        private static ulong FindDivisor(ulong number)
        {
            for (ulong c = 1; ; c++)
            {
                // x and y are positions in the sequence x -> x^2 + c (mod number); y advances twice as fast.
                // When the two positions are equal modulo a divisor, that divisor divides their difference.
                ulong x = 2;
                ulong y = 2;
                ulong divisor = 1;
                while (divisor == 1)
                {
                    x = Step(x, c, number);
                    y = Step(Step(y, c, number), c, number);
                    divisor = GreatestCommonDivisor(x > y ? x - y : y - x, number);
                }

                // The whole number is found when the sequence repeats: another constant is used.
                if (divisor != number)
                {
                    return divisor;
                }
            }
        }

        private static ulong Step(ulong x, ulong c, ulong modulus)
        {
            ulong square = MulMod(x, x, modulus);
            // square + c without overflow
            return square >= modulus - c ? square - (modulus - c) : square + c;
        }

        private static ulong GreatestCommonDivisor(ulong a, ulong b)
        {
            while (b != 0)
            {
                ulong remainder = a % b;
                a = b;
                b = remainder;
            }

            return a;
        }

        private static ulong PowMod(ulong value, ulong exponent, ulong modulus)
        {
            ulong result = 1;
            value %= modulus;
            while (exponent > 0)
            {
                if ((exponent & 1) == 1)
                {
                    result = MulMod(result, value, modulus);
                }

                value = MulMod(value, value, modulus);
                exponent >>= 1;
            }

            return result;
        }

        private static ulong MulMod(ulong a, ulong b, ulong modulus)
        {
            if (a <= uint.MaxValue && b <= uint.MaxValue)
            {
                return a * b % modulus;
            }

#if NET
            return (ulong)((System.UInt128)a * b % modulus);
#else
            return (ulong)((BigInteger)a * b % modulus);
#endif
        }
    }
}
