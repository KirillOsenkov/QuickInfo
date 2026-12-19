using System;
using System.Reflection;

namespace QuickInfo
{
    /// <summary>
    /// The name of a processor that is displayed above its answer, and the place of its answer
    /// among the answers of the other processors.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class ProcessorAttribute : Attribute
    {
        /// <summary>
        /// The order of a processor without this attribute.
        /// </summary>
        public const int DefaultOrder = 100;

        public ProcessorAttribute(string name)
        {
            Name = name;
        }

        public string Name { get; }

        /// <summary>
        /// Answers are displayed in ascending order. A processor that answers only what the query
        /// asks for (a calculation, a conversion) has a low number. A processor that answers many
        /// queries, such as a search in names, has a high number: for "red" the color is displayed
        /// before the airport of Redding.
        /// </summary>
        public int Order { get; set; } = DefaultOrder;

        public static string GetName(Type processorType)
        {
            return processorType.GetTypeInfo().GetCustomAttribute<ProcessorAttribute>()?.Name ?? processorType.Name;
        }

        public static int GetOrder(Type processorType)
        {
            return processorType.GetTypeInfo().GetCustomAttribute<ProcessorAttribute>()?.Order ?? DefaultOrder;
        }
    }
}
