using System;
using System.Collections.Generic;

namespace DrMole.Application
{
    // F02 periodic-table search by symbol, name or atomic number. Case-insensitive; the best matches come first:
    // exact symbol, exact name, atomic number, name start, symbol start, then name contains.
    public static class ElementSearch
    {
        public static List<ReferenceElement> Find(IEnumerable<ReferenceElement> elements, string query, Func<string, string> displayName = null)
        {
            var ranked = new List<(int rank, ReferenceElement element)>();
            var q = (query ?? "").Trim();
            if (q.Length == 0) return new List<ReferenceElement>();
            bool number = int.TryParse(q, out int atomicNumber);
            foreach (var e in elements)
            {
                int rank = Rank(e, q, number, atomicNumber);
                if (!number && displayName != null)
                {
                    var localized = displayName(e.Name);
                    if (string.Equals(localized, q, StringComparison.OrdinalIgnoreCase)) rank = rank < 0 ? 1 : Math.Min(rank, 1);
                    else if (localized != null && localized.StartsWith(q, StringComparison.OrdinalIgnoreCase)) rank = rank < 0 ? 3 : Math.Min(rank, 3);
                }
                if (rank >= 0) ranked.Add((rank, e));
            }
            ranked.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : a.element.AtomicNumber.CompareTo(b.element.AtomicNumber));
            var result = new List<ReferenceElement>(ranked.Count);
            foreach (var r in ranked) result.Add(r.element);
            return result;
        }

        static int Rank(ReferenceElement e, string q, bool number, int atomicNumber)
        {
            const StringComparison ignore = StringComparison.OrdinalIgnoreCase;
            if (number) return e.AtomicNumber == atomicNumber ? 2 : -1;
            if (string.Equals(e.Symbol, q, ignore)) return 0;
            if (string.Equals(e.Name, q, ignore)) return 1;
            if (e.Name.StartsWith(q, ignore)) return 3;
            if (e.Symbol.StartsWith(q, ignore)) return 4;
            if (q.Length >= 3 && e.Name.IndexOf(q, ignore) >= 0) return 5;
            return -1;
        }
    }
}
