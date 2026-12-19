using System;
using System.Globalization;
using GuiLabs.MathParser;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    public class Math : IProcessor
    {
        private static readonly Random random = new Random();

        public static double Random(double lowerBound, double upperBound)
        {
            return lowerBound + Random() * (upperBound - lowerBound);
        }

        public static double Rnd(double lowerBound, double upperBound)
        {
            return Random(lowerBound, upperBound);
        }

        public static double Random(double upperBound)
        {
            return Random() * upperBound;
        }

        public static double Rnd(double upperBound)
        {
            return Random(upperBound);
        }

        public static double Random()
        {
            // System.Random is not thread-safe, and this instance is used by all threads.
            lock (random)
            {
                return random.NextDouble();
            }
        }

        public static double Rnd()
        {
            return Random();
        }

        static Math()
        {
            Binder.Default.RegisterStaticMethods<Math>();
        }

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("(2 + 3) * 4", ""),
                    ("cos(pi / 4)", ""),
                    ("rnd", "Random number [0; 1)"),
                    ("Random(50, 100)", "Random number [50; 100)"));
            }

            // The math parser reads numbers with the culture of the thread. With the invariant
            // culture "1.5" is one and a half, whatever the culture of the process is.
            var previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                return Evaluate(query);
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        private static object Evaluate(Query query)
        {
            var compiler = new Compiler();
            var result = compiler.CompileExpression(query.OriginalInput);
            if (result.IsSuccess)
            {
                double output;
                try
                {
                    output = result.Expression();
                }
                catch (Exception ex)
                {
                    return FixedParagraph(ex.ToString());
                }

                var outputText = output.ToString(CultureInfo.InvariantCulture);
                if (outputText == query.OriginalInputTrim)
                {
                    // tautology
                    return null;
                }

                return FixedParagraph(outputText);
            }

            return null;
        }
    }
}
