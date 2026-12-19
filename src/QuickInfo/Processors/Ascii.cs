using System;
using System.Collections.Generic;
using System.Text;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("ASCII", Order = 30)]
    public class Ascii : IProcessor
    {
        // the abbreviation, the name and the C escape sequence of the control codes 0 to 31
        private static readonly (string abbreviation, string name, string escape)[] controlCodes =
        {
            ("NUL", "Null", "\\0"),
            ("SOH", "Start of Heading", null),
            ("STX", "Start of Text", null),
            ("ETX", "End of Text", null),
            ("EOT", "End of Transmission", null),
            ("ENQ", "Enquiry", null),
            ("ACK", "Acknowledge", null),
            ("BEL", "Bell", "\\a"),
            ("BS", "Backspace", "\\b"),
            ("HT", "Horizontal Tab", "\\t"),
            ("LF", "Line Feed", "\\n"),
            ("VT", "Vertical Tab", "\\v"),
            ("FF", "Form Feed", "\\f"),
            ("CR", "Carriage Return", "\\r"),
            ("SO", "Shift Out", null),
            ("SI", "Shift In", null),
            ("DLE", "Data Link Escape", null),
            ("DC1", "Device Control 1 (XON)", null),
            ("DC2", "Device Control 2", null),
            ("DC3", "Device Control 3 (XOFF)", null),
            ("DC4", "Device Control 4", null),
            ("NAK", "Negative Acknowledge", null),
            ("SYN", "Synchronous Idle", null),
            ("ETB", "End of Transmission Block", null),
            ("CAN", "Cancel", null),
            ("EM", "End of Medium", null),
            ("SUB", "Substitute", null),
            ("ESC", "Escape", "\\e"),
            ("FS", "File Separator", null),
            ("GS", "Group Separator", null),
            ("RS", "Record Separator", null),
            ("US", "Unit Separator", null),
        };

        private const int Space = 32;
        private const int Delete = 127;
        private const int NoBreakSpace = 160;
        private const int SoftHyphen = 173;

        /// <summary>
        /// Returns the abbreviation of a character that has no visible form (CR for 13),
        /// or null for a character that is displayed as itself.
        /// </summary>
        public static string GetAbbreviation(int code)
        {
            if (code >= 0 && code < controlCodes.Length)
            {
                return controlCodes[code].abbreviation;
            }

            switch (code)
            {
                case Space:
                    return "SP";
                case Delete:
                    return "DEL";
                case NoBreakSpace:
                    return "NBSP";
                case SoftHyphen:
                    return "SHY";
                default:
                    return null;
            }
        }

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("ascii", "ASCII table"),
                    ("CR", "ASCII control code by its abbreviation or escape sequence (\\r)"));
            }

            var input = query.OriginalInputTrim;
            if (input.Equals("ascii", StringComparison.OrdinalIgnoreCase))
            {
                return AsciiTable();
            }

            // A code from 0 to 127 as a decimal number, or as a hex number with two digits or with "0x":
            // "13", "0D" and "0x0D". The letter "a" alone is not the code 10.
            var integer = query.TryGetStructure<Integer>();
            if (integer != null &&
                integer.Value >= 0 &&
                integer.Value <= Delete &&
                (integer.Kind == IntegerKind.Decimal ||
                 (integer.Kind == IntegerKind.Hexadecimal &&
                  (input.Length == 2 || input.StartsWith("0x", StringComparison.OrdinalIgnoreCase)))))
            {
                return Describe((int)integer.Value);
            }

            // The abbreviation in upper case: "CR", and not "cr" or "can".
            // The escape sequence: "\r".
            for (int code = 0; code < controlCodes.Length; code++)
            {
                if (input == controlCodes[code].abbreviation || (input.Length == 2 && input == controlCodes[code].escape))
                {
                    return Describe(code);
                }
            }

            if (input == "DEL")
            {
                return Describe(Delete);
            }

            return null;
        }

        private static object Describe(int code)
        {
            string text;
            if (code < controlCodes.Length)
            {
                var control = controlCodes[code];
                text = control.abbreviation + " (" + control.name + ")";
                if (control.escape != null)
                {
                    text += " " + control.escape;
                }
            }
            else if (code == Space)
            {
                text = "SP (Space)";
            }
            else if (code == Delete)
            {
                text = "DEL (Delete)";
            }
            else
            {
                text = ((char)code).ToString();
            }

            return FixedParagraph($"ASCII {code} = 0x{code.ToHexByte()} = {text}");
        }

        private object AsciiTable()
        {
            int columns = 8;
            int columnLength = 256 / columns;

            var headerRow = new List<object>();

            for (int i = 0; i < columns; i++)
            {
                headerRow.Add(new Node
                {
                    Kind = NodeKinds.ColumnHeader,
                    Text = "code",
                    Style = NodeStyles.AsciiColumnHeaderCode
                });
                headerRow.Add(new Node
                {
                    Kind = NodeKinds.ColumnHeader,
                    Text = "hex",
                    Style = NodeStyles.AsciiColumnHeaderHex
                });
                headerRow.Add(new Node
                {
                    Kind = NodeKinds.ColumnHeader,
                    Text = "char"
                });
            }

            var rows = new List<object>();
            rows.Add(new Node
            {
                Kind = NodeKinds.Row,
                List = headerRow
            });

            var encoding = Encoding.GetEncoding("latin1");

            for (int i = 0; i < columnLength; i++)
            {
                var row = new List<object>();

                for (int column = 0; column < columns; column++)
                {
                    int character = i + column * columnLength;
                    row.Add(new Node
                    {
                        Kind = NodeKinds.Cell,
                        Style = NodeStyles.AsciiColumnCode,
                        Text = character.ToString()
                    });
                    row.Add(new Node
                    {
                        Kind = NodeKinds.Cell,
                        Style = NodeStyles.AsciiColumnHex,
                        Text = character.ToHex()
                    });

                    // a character without a visible form is displayed as its abbreviation
                    var abbreviation = GetAbbreviation(character);
                    var text = abbreviation ?? encoding.GetString(new byte[] { (byte)character });
                    row.Add(new Node
                    {
                        Kind = NodeKinds.Cell,
                        Text = text,
                        Style = abbreviation != null ? NodeStyles.AsciiColumnName : NodeStyles.AsciiColumnChar
                    });
                }

                rows.Add(new Node
                {
                    Kind = NodeKinds.Row,
                    List = row
                });
            }

            return new Node
            {
                Kind = NodeKinds.Table,
                Style = NodeStyles.Ascii,
                List = rows
            };
        }
    }
}
