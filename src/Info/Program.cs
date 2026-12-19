using System;
using QuickInfo;

namespace Info
{
    class Program
    {
        static void Main(string[] args)
        {
            // Without this, emoji and CJK characters are written as "?" on a console with a legacy code page.
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            var commandLine = string.Join(" ", args);
            var engine = new Engine
            (
                typeof(Ascii),
                typeof(Base64),
                typeof(Chinese),
                typeof(Cidr),
                typeof(Color),
                typeof(ColorContrast),
                typeof(Cron),
                typeof(QuickInfo.DateAndTime),
                typeof(DotNetFormat),
                typeof(Emoticons),
                typeof(Factor),
                typeof(Fraction),
                typeof(GuidInfo),
                typeof(Hash),
                typeof(Hex),
                typeof(HResult),
                typeof(HtmlEntities),
                typeof(Jwt),
                typeof(Roman),
                typeof(HttpStatusCode),
                typeof(QuickInfo.Math),
                typeof(Nato),
                typeof(NTStatusError),
                typeof(NumberList),
                typeof(Password),
                typeof(Percent),
                typeof(RandomGuid),
                typeof(RandomThings),
                typeof(TextStyles),
                typeof(TimeZones),
                typeof(Unicode),
                typeof(UnitConverter),
                typeof(UrlDecode),
                typeof(Win32Error)
            );
            var query = new Query(commandLine);
            var answers = engine.GetResults(query);
            bool first = true;
            foreach (var answer in answers)
            {
                if (first)
                {
                    first = false;
                }
                else
                {
                    Console.WriteLine();
                }

                ConsoleRenderer.RenderObject(answer.processorName, answer.resultNode);
            }
        }
    }
}
