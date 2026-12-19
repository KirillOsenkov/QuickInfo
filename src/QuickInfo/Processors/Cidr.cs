using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// The addresses of a network in CIDR notation: 192.168.1.0/24 or 2001:db8::/32.
    /// </summary>
    [Processor("Network", Order = 10)]
    public class Cidr : IProcessor
    {
        private static readonly Regex ipv4 = new Regex(
            @"^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})\s*/\s*(\d{1,2})$", RegexOptions.Compiled);

        private static readonly Regex ipv6 = new Regex(
            @"^([0-9a-f:]{2,39})\s*/\s*(\d{1,3})$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("192.168.1.0/24", "Addresses of a network (CIDR)"),
                    ("2001:db8::/32", ""));
            }

            var input = query.OriginalInputTrim;
            if (input.Length < 4 || input.Length > 50)
            {
                return null;
            }

            var rows = GetIPv4(input) ?? GetIPv6(input);
            if (rows == null)
            {
                return null;
            }

            return NameValueTable(null, right => right.Style = NodeStyles.Fixed, rows.ToArray());
        }

        private static List<(string, string)> GetIPv4(string input)
        {
            var match = ipv4.Match(input);
            if (!match.Success)
            {
                return null;
            }

            var culture = CultureInfo.InvariantCulture;
            uint address = 0;
            for (int i = 1; i <= 4; i++)
            {
                int part = int.Parse(match.Groups[i].Value, culture);
                if (part > 255)
                {
                    return null;
                }

                address = (address << 8) | (uint)part;
            }

            int prefix = int.Parse(match.Groups[5].Value, culture);
            if (prefix > 32)
            {
                return null;
            }

            uint mask = prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);
            uint network = address & mask;
            uint broadcast = network | ~mask;
            long count = 1L << (32 - prefix);

            var rows = new List<(string, string)>
            {
                ("Network:", Format(network) + "/" + prefix.ToString(culture)),
                ("Netmask:", Format(mask)),
                ("Wildcard:", Format(~mask)),
            };

            if (prefix <= 30)
            {
                // the first address is the network and the last one is the broadcast address
                rows.Add(("Broadcast:", Format(broadcast)));
                rows.Add(("First host:", Format(network + 1)));
                rows.Add(("Last host:", Format(broadcast - 1)));
                rows.Add(("Hosts:", (count - 2).ToString("N0", culture)));
            }
            else
            {
                // a link between two hosts (RFC 3021), or one host
                rows.Add(("First address:", Format(network)));
                rows.Add(("Last address:", Format(broadcast)));
            }

            rows.Add(("Addresses:", count.ToString("N0", culture)));

            if (address != network)
            {
                rows.Insert(0, ("Address:", Format(address)));
            }

            return rows;
        }

        private static string Format(uint address)
        {
            return string.Join(".", new[] { address >> 24, (address >> 16) & 255, (address >> 8) & 255, address & 255 }
                .Select(part => part.ToString(CultureInfo.InvariantCulture)));
        }

        private static List<(string, string)> GetIPv6(string input)
        {
            var match = ipv6.Match(input);
            if (!match.Success || match.Groups[1].Value.IndexOf(':') == -1)
            {
                return null;
            }

            var culture = CultureInfo.InvariantCulture;
            int prefix = int.Parse(match.Groups[2].Value, culture);
            if (prefix > 128 ||
                !IPAddress.TryParse(match.Groups[1].Value, out var address) ||
                address.AddressFamily != AddressFamily.InterNetworkV6)
            {
                return null;
            }

            var bytes = address.GetAddressBytes();
            var first = (byte[])bytes.Clone();
            var last = (byte[])bytes.Clone();
            for (int bit = prefix; bit < 128; bit++)
            {
                byte bitMask = (byte)(0x80 >> (bit % 8));
                first[bit / 8] &= (byte)~bitMask;
                last[bit / 8] |= bitMask;
            }

            var count = BigInteger.Pow(2, 128 - prefix);
            string countText = count.ToString("N0", culture);
            if (prefix < 96)
            {
                countText = "2^" + (128 - prefix).ToString(culture) + " = " + countText;
            }

            return new List<(string, string)>
            {
                ("Network:", new IPAddress(first) + "/" + prefix.ToString(culture)),
                ("First address:", new IPAddress(first).ToString()),
                ("Last address:", new IPAddress(last).ToString()),
                ("Addresses:", countText),
            };
        }
    }
}
