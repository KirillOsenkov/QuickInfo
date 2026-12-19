namespace QuickInfo
{
    public class Unit
    {
        /// <summary>
        /// The texts that a query can have for the unit.
        /// </summary>
        public string[] Names { get; set; }

        /// <summary>
        /// The text of the unit in a result, if it is the same for every number: "km/h", "°C".
        /// Without it and without <see cref="Plural"/>, the first of the <see cref="Names"/> is displayed.
        /// </summary>
        public string Symbol { get; set; }

        /// <summary>
        /// The texts of a unit that is displayed as a word: "1 gallon" and "2 gallons".
        /// </summary>
        public string Singular { get; set; }

        public string Plural { get; set; }

        public Unit(params string[] names)
        {
            this.Names = names;
        }

        /// <summary>
        /// The text of the unit after the given number in a result.
        /// </summary>
        public string GetDisplayName(double value)
        {
            if (Plural != null)
            {
                return value == 1 || value == -1 ? Singular : Plural;
            }

            return Symbol ?? Names[0];
        }

        public override string ToString()
        {
            return Names[0];
        }
    }
}
