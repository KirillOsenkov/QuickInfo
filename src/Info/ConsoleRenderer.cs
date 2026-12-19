using System;
using QuickInfo;

namespace Info
{
    public class ConsoleRenderer
    {
        public static void RenderObject(string processorName, object resultNode)
        {
            Console.WriteLine(TextRenderer.Render(resultNode));
        }
    }
}
