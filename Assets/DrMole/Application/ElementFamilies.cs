namespace DrMole.Application
{
    // Filters operate on the reference table's sourced category strings, independently of bonding rules.
    public static class ElementFamilies
    {
        public const string Metals = "Metals";
        public const string Nonmetals = "Nonmetals";

        public static bool Matches(string filter, string category)
        {
            if (filter == null || filter == category) return true;
            return category switch
            {
                "Alkali metal" or "Alkaline earth metal" or "Transition metal" or "Post-transition metal"
                    or "Lanthanide" or "Actinide" => filter == Metals,
                "Nonmetal" or "Halogen" or "Noble gas" => filter == Nonmetals,
                _ => false, // Metalloids have their own column between the two groups.
            };
        }
    }
}
