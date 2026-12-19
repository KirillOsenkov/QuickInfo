using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// The hash of the UTF-8 bytes of a text: "md5 hello", "sha256 hello", "crc32 hello".
    /// "hash hello" displays all of them.
    /// </summary>
    [Processor("Hash", Order = 10)]
    public class Hash : IProcessor
    {
        private static readonly (string name, string[] prefixes, Func<byte[], byte[]> compute)[] algorithms =
        {
            ("MD5", new[] { "md5" }, bytes => Compute(MD5.Create(), bytes)),
            ("SHA-1", new[] { "sha1", "sha-1" }, bytes => Compute(SHA1.Create(), bytes)),
            ("SHA-256", new[] { "sha256", "sha-256" }, bytes => Compute(SHA256.Create(), bytes)),
            ("SHA-384", new[] { "sha384", "sha-384" }, bytes => Compute(SHA384.Create(), bytes)),
            ("SHA-512", new[] { "sha512", "sha-512" }, bytes => Compute(SHA512.Create(), bytes)),
            ("CRC-32", new[] { "crc32", "crc-32", "crc" }, bytes => Crc32(bytes)),
        };

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("sha256 hello", "Hash of a text: md5, sha1, sha256, sha384, sha512, crc32"),
                    ("hash hello", "All hashes of a text"));
            }

            var input = query.OriginalInputTrim;
            int space = input.IndexOf(' ');
            if (space < 1 || space == input.Length - 1)
            {
                return null;
            }

            var prefix = input.Substring(0, space);
            var bytes = Encoding.UTF8.GetBytes(input.Substring(space + 1));

            if (string.Equals(prefix, "hash", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(prefix, "hashes", StringComparison.OrdinalIgnoreCase))
            {
                var rows = new List<(string, string)>();
                foreach (var algorithm in algorithms)
                {
                    rows.Add((algorithm.name + ":", ToHex(algorithm.compute(bytes))));
                }

                return NameValueTable(null, right => right.Style = NodeStyles.Fixed, rows.ToArray());
            }

            foreach (var algorithm in algorithms)
            {
                foreach (var name in algorithm.prefixes)
                {
                    if (string.Equals(prefix, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return new object[]
                        {
                            Label(algorithm.name + ":"),
                            FixedParagraph(ToHex(algorithm.compute(bytes)))
                        };
                    }
                }
            }

            return null;
        }

        private static byte[] Compute(HashAlgorithm algorithm, byte[] bytes)
        {
            using (algorithm)
            {
                return algorithm.ComputeHash(bytes);
            }
        }

        public static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }

            return sb.ToString();
        }

        private static readonly uint[] crcTable = CreateCrcTable();

        private static uint[] CreateCrcTable()
        {
            // the polynomial of zip, gzip and png, with its bits in reverse order
            const uint polynomial = 0xEDB88320;
            var table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint value = i;
                for (int bit = 0; bit < 8; bit++)
                {
                    value = (value & 1) != 0 ? (value >> 1) ^ polynomial : value >> 1;
                }

                table[i] = value;
            }

            return table;
        }

        /// <summary>
        /// The CRC-32 checksum of zip, gzip and png, as four bytes with the highest byte first.
        /// </summary>
        public static byte[] Crc32(byte[] bytes)
        {
            uint crc = 0xFFFFFFFF;
            foreach (var b in bytes)
            {
                crc = crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
            }

            crc ^= 0xFFFFFFFF;
            return new[] { (byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc };
        }
    }
}
