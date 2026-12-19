using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// "base64 Hello" encodes the UTF-8 bytes of the text, and "SGVsbG8=" is decoded.
    /// </summary>
    [Processor("Base64", Order = 10)]
    public class Base64 : IProcessor
    {
        // Text of 8 letters is Base64 of 6 bytes, and these are seldom readable text by accident.
        // Shorter text is decoded only with the "base64" prefix or with the "=" at the end.
        private const int MinLengthWithoutPadding = 8;

        private static readonly UTF8Encoding strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("base64 Hello", "Encode in Base64"),
                    ("SGVsbG8=", "Decode from Base64"));
            }

            var input = query.OriginalInputTrim;

            const string prefix = "base64 ";
            if (input.Length > prefix.Length && input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var text = input.Substring(prefix.Length).Trim();
                var result = new List<object>
                {
                    Label("Base64 encoded:"),
                    FixedParagraph(Convert.ToBase64String(Encoding.UTF8.GetBytes(text)))
                };

                // The text can be Base64 itself. Bytes that are not text are displayed
                // only for a longer text: a short word such as "test" is Base64 by accident.
                var bytes = TryDecode(text);
                if (bytes != null && bytes.Length > 0)
                {
                    var decoded = TryGetText(bytes);
                    if (decoded != null || text.Length >= MinLengthWithoutPadding)
                    {
                        result.Add(Label(decoded != null ? "Base64 decoded:" : "Base64 decoded bytes:"));
                        result.Add(FixedParagraph(decoded ?? ToHexBytes(bytes)));
                    }
                }

                return result;
            }

            if (input.Length >= MinLengthWithoutPadding || input.EndsWith("=", StringComparison.Ordinal))
            {
                var bytes = TryDecode(input);
                if (bytes != null && bytes.Length > 0)
                {
                    var decoded = TryGetText(bytes);
                    if (decoded != null)
                    {
                        return new object[]
                        {
                            Label("Base64 decoded:"),
                            FixedParagraph(decoded)
                        };
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Decodes Base64 text, with the characters "+/" or the URL-safe "-_", with or without
        /// the "=" at the end. Returns null if the text is not Base64.
        /// </summary>
        public static byte[] TryDecode(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 4096)
            {
                return null;
            }

            int padding = 0;
            int length = text.Length;
            while (length > 0 && text[length - 1] == '=' && padding < 2)
            {
                length--;
                padding++;
            }

            if (length == 0)
            {
                return null;
            }

            var sb = new StringBuilder(length + 2);
            for (int i = 0; i < length; i++)
            {
                char c = text[i];
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '+' || c == '/')
                {
                    sb.Append(c);
                }
                else if (c == '-')
                {
                    sb.Append('+');
                }
                else if (c == '_')
                {
                    sb.Append('/');
                }
                else
                {
                    return null;
                }
            }

            // 4 characters are 3 bytes; a group of one character at the end is not possible
            int remainder = length % 4;
            if (remainder == 1 || (padding > 0 && remainder + padding != 4))
            {
                return null;
            }

            if (remainder > 0)
            {
                sb.Append('=', 4 - remainder);
            }

            try
            {
                return Convert.FromBase64String(sb.ToString());
            }
            catch (FormatException)
            {
                return null;
            }
        }

        /// <summary>
        /// Returns the bytes as text if they are UTF-8 text without control characters, and null otherwise.
        /// </summary>
        public static string TryGetText(byte[] bytes)
        {
            var text = strictUtf8.GetString(bytes);

            // an invalid byte sequence is decoded as U+FFFD
            if (text.IndexOf('\uFFFD') != -1)
            {
                return null;
            }

            if (text.Any(c => char.IsControl(c) && c != '\n' && c != '\r' && c != '\t'))
            {
                return null;
            }

            return text;
        }

        private static string ToHexBytes(byte[] bytes)
        {
            return string.Join(" ", bytes.Select(b => b.ToString("X2")));
        }
    }
}
