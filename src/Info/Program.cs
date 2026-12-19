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
                typeof(Chinese),
                typeof(Color),
                typeof(QuickInfo.DateAndTime),
                typeof(Emoticons),
                typeof(Factor),
                typeof(Hex),
                typeof(HResult),
                typeof(Roman),
                typeof(HttpStatusCode),
                typeof(QuickInfo.Math),
                typeof(NTStatusError),
                typeof(NumberList),
                typeof(RandomGuid),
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
