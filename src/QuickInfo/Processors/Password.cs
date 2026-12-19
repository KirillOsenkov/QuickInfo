using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Random passwords: "password", or "password 32" for a length of 32 characters.
    /// </summary>
    /// <remarks>
    /// The web page generates the passwords for this query itself (see getLocalResult in scripts.js)
    /// and does not send the query, so that a password is not sent over the network. This class
    /// answers the query for the console app and for a direct call of the API, and it has the
    /// entry of the help table.
    /// </remarks>
    [Processor("Password", Order = 10)]
    public class Password : IProcessor
    {
        public const int DefaultLength = 20;
        public const int MinLength = 4;
        public const int MaxLength = 128;

        private const string Lower = "abcdefghijklmnopqrstuvwxyz";
        private const string Upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string Digits = "0123456789";
        private const string Symbols = "!@#$%^&*-_=+?";

        private static readonly Regex pattern = new Regex(
            @"^(?:password|passwd|pwd|random password)(?:\s+(\d{1,3}))?$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("password", "Random passwords (the web page generates them in the browser)"),
                    ("password 32", "Random passwords of 32 characters"));
            }

            var match = pattern.Match(query.OriginalInputTrim);
            if (!match.Success)
            {
                return null;
            }

            int length = DefaultLength;
            if (match.Groups[1].Success)
            {
                length = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                if (length < MinLength || length > MaxLength)
                {
                    return null;
                }
            }

            return NameValueTable(
                null,
                right => right.Style = NodeStyles.Fixed,
                ("Letters, digits and symbols:", Generate(length, Lower, Upper, Digits, Symbols)),
                ("Letters and digits:", Generate(length, Lower, Upper, Digits)),
                ("Lower-case letters and digits:", Generate(length, Lower, Digits)));
        }

        /// <summary>
        /// Returns a random text of characters from the given sets, with at least one character of each set.
        /// </summary>
        public static string Generate(int length, params string[] characterSets)
        {
            if (length < characterSets.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(length));
            }

            var all = string.Concat(characterSets);
            using (var generator = RandomNumberGenerator.Create())
            {
                while (true)
                {
                    var password = new char[length];
                    for (int i = 0; i < length; i++)
                    {
                        password[i] = all[GetRandomNumber(generator, all.Length)];
                    }

                    if (characterSets.All(set => password.Any(c => set.IndexOf(c) != -1)))
                    {
                        return new string(password);
                    }
                }
            }
        }

        /// <summary>
        /// Returns a random number from 0 to count - 1, each with the same probability.
        /// </summary>
        private static int GetRandomNumber(RandomNumberGenerator generator, int count)
        {
            // A random 32-bit number modulo count favours the low remainders unless count divides 2^32.
            // The numbers above the largest multiple of count are not used.
            uint limit = uint.MaxValue - uint.MaxValue % (uint)count;
            var bytes = new byte[4];
            while (true)
            {
                generator.GetBytes(bytes);
                uint value = BitConverter.ToUInt32(bytes, 0);
                if (value < limit)
                {
                    return (int)(value % (uint)count);
                }
            }
        }
    }
}
