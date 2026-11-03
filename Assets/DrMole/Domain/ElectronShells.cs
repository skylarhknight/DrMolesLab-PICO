using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    // Electrons per principal shell (n = 1, 2, ...) for the simplified Bohr model on the element panel.
    public static class ElectronShells
    {
        static readonly Dictionary<string, string> Cores = new Dictionary<string, string>
        {
            { "He", "1s2" },
            { "Ne", "[He]2s2 2p6" },
            { "Ar", "[Ne]3s2 3p6" },
            { "Kr", "[Ar]3d10 4s2 4p6" },
            { "Xe", "[Kr]4d10 5s2 5p6" },
            { "Rn", "[Xe]4f14 5d10 6s2 6p6" },
        };

        // Madelung filling order, used only when a configuration is missing or unreadable.
        static readonly string[] Aufbau =
        {
            "1s", "2s", "2p", "3s", "3p", "4s", "3d", "4p", "5s", "4d", "5p", "6s", "4f", "5d", "6p", "7s", "5f", "6d", "7p",
        };

        // Shell counts from a configuration such as "[Xe]6s2 4f14 5d1"; a trailing "(predicted)" note is ignored.
        // Null when the text cannot be read.
        public static int[] FromConfiguration(string configuration)
        {
            if (string.IsNullOrWhiteSpace(configuration)) return null;
            var counts = new int[8];
            return Accumulate(configuration, counts, 0) ? Trim(counts) : null;
        }

        // Madelung filling; ignores the real exceptions (Cr, Cu, Pd, ...), so content supplies configurations.
        public static int[] FromAtomicNumber(int atomicNumber)
        {
            if (atomicNumber < 1) throw new ArgumentOutOfRangeException(nameof(atomicNumber));
            var counts = new int[8];
            int left = atomicNumber;
            foreach (var orbital in Aufbau)
            {
                if (left == 0) break;
                int capacity = Capacity(orbital[1]);
                int n = orbital[0] - '0';
                int take = Math.Min(capacity, left);
                counts[n] += take;
                left -= take;
            }
            return Trim(counts);
        }

        public static int Sum(int[] shells)
        {
            int total = 0;
            foreach (var s in shells) total += s;
            return total;
        }

        static bool Accumulate(string text, int[] counts, int depth)
        {
            if (depth > Cores.Count) return false;
            int paren = text.IndexOf('(');
            if (paren >= 0) text = text.Substring(0, paren);
            text = text.Trim();
            if (text.StartsWith("["))
            {
                int close = text.IndexOf(']');
                if (close < 0 || !Cores.TryGetValue(text.Substring(1, close - 1), out var core)) return false;
                if (!Accumulate(core, counts, depth + 1)) return false;
                text = text.Substring(close + 1);
            }
            foreach (var token in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                // Each token is <n><l><count>, e.g. 4f14.
                if (token.Length < 3 || token[0] < '1' || token[0] > '7' || Capacity(token[1]) == 0) return false;
                if (!int.TryParse(token.Substring(2), out var electrons) || electrons < 1 || electrons > Capacity(token[1]))
                    return false;
                counts[token[0] - '0'] += electrons;
            }
            return true;
        }

        static int Capacity(char subshell) => subshell switch
        {
            's' => 2,
            'p' => 6,
            'd' => 10,
            'f' => 14,
            _ => 0,
        };

        static int[] Trim(int[] counts)
        {
            int last = counts.Length - 1;
            while (last > 0 && counts[last] == 0) last--;
            var shells = new int[last];
            Array.Copy(counts, 1, shells, 0, last);
            return shells;
        }
    }
}
