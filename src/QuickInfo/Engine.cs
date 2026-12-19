using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace QuickInfo
{
    public class Engine
    {
        private List<IProcessor> processors = new List<IProcessor>();

        public Engine() : this(new[] { typeof(Engine).Assembly })
        {
        }

        public Engine(params Assembly[] assemblies)
        {
            if (assemblies.Length == 0)
            {
                assemblies = new[] { typeof(Engine).Assembly };
            }

            foreach (var assembly in assemblies)
            {
                var processorTypes = assembly
                    .GetTypes()
                    .Where(t => t.GetTypeInfo().ImplementedInterfaces.Contains(typeof(IProcessor)) && !t.IsAbstract);
                processors.AddRange(processorTypes.Select(t => (IProcessor)Activator.CreateInstance(t)));
            }

            SortProcessors();
        }

        public Engine(params Type[] types)
        {
            var instances = types.Select(t => (IProcessor)Activator.CreateInstance(t));
            processors.AddRange(instances);
            SortProcessors();
        }

        // the name that is displayed for each processor, by the name of its class
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> displayNames =
            new System.Collections.Concurrent.ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        private void SortProcessors()
        {
            // by the order of ProcessorAttribute, and processors of the same order by the name of the class
            processors = processors
                .OrderBy(p => ProcessorAttribute.GetOrder(p.GetType()))
                .ThenBy(p => p.GetType().Name, StringComparer.Ordinal)
                .ToList();

            foreach (var processor in processors)
            {
                var type = processor.GetType();
                displayNames[type.Name] = ProcessorAttribute.GetName(type);
            }
        }

        /// <summary>
        /// Returns the name to display for a processor: "Color contrast" for "ColorContrast".
        /// </summary>
        /// <param name="processorName">The name of the class of the processor, as <see cref="GetResults"/> returns it.</param>
        public static string GetDisplayName(string processorName)
        {
            if (processorName != null && displayNames.TryGetValue(processorName, out var displayName))
            {
                return displayName;
            }

            return processorName;
        }

        public IEnumerable<IProcessor> Processors => processors;

        public IEnumerable<(string processorName, object resultNode)> GetResults(Query query)
        {
            List<(string processorName, object resultNode)> results = new List<(string, object)>();
            foreach (var processor in Processors)
            {
                //var sw = Stopwatch.StartNew();

                var result = processor.GetResult(query);

                if (result != null && query.IsHelp && query.HelpFilter != null)
                {
                    // "? color": all help entries of a processor with this text in its name,
                    // and of the other processors the entries that have the text
                    string name = GetDisplayName(processor.GetType().Name);
                    if (name.IndexOf(query.HelpFilter, StringComparison.OrdinalIgnoreCase) == -1)
                    {
                        result = HelpFilter.Apply(result, query.HelpFilter);
                    }
                }

                if (result != null)
                {
                    results.Add((processor.GetType().Name, result));
                }

                //var elapsed = sw.Elapsed.ToString(@"s\.fffff");
                //if (elapsed != "0.00000")
                //{
                //    results.Add(("Timing for: " + processor.GetType().Name, $"{processor.GetType().Name}: {elapsed}"));
                //}
            }

            return results;
        }
    }
}
