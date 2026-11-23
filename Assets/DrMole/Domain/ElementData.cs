using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    // F02 whole-table building: atomic number, period, group (0 = La-Lu and Ac-Lr rows), family and the cation charges a
    // metal can be taken in, generated from periodic-table.json (S18, PubChem). Cations are the source's positive
    // oxidation states from +1 to +6 in its order (the first is the dispenser default), and in the p-block no more than
    // the group's valence electrons with an even count left (no Fl+ radical). Higher states are covalent or oxo
    // chemistry outside this lab's ionic model. The CHEM01-08 elements keep their hand-written rows in ConnectionRules
    // and LocalStates; their Family here only mirrors those rules.
    public static class ElementData
    {
        public enum Family { Covalent, Metal, NobleGas }

        readonly struct Row
        {
            public readonly int AtomicNumber, Period, Group;
            public readonly Family Family;
            public readonly int[] Cations;

            public Row(int atomicNumber, int period, int group, Family family, int[] cations)
            {
                AtomicNumber = atomicNumber;
                Period = period;
                Group = group;
                Family = family;
                Cations = cations;
            }
        }

        public static int AtomicNumber(Element element) => Get(element).AtomicNumber;
        public static int Period(Element element) => Get(element).Period;
        public static int Group(Element element) => Get(element).Group;
        public static Family FamilyOf(Element element) => Get(element).Family;
        public static IReadOnlyList<int> Cations(Element element) => Get(element).Cations;

        // Groups 3-12: transition metals, which bond to ligands by coordination (C14).
        public static bool IsDBlock(Element element)
        {
            var row = Get(element);
            return row.Family == Family.Metal && row.Group >= 3 && row.Group <= 12;
        }

        // d- and f-block ions may be open-shell (Fe3+ is d5), so their electron count need not be even.
        public static bool OpenShellIons(Element element)
        {
            var row = Get(element);
            return row.Family == Family.Metal && (row.Group == 0 || row.Group >= 3 && row.Group <= 12);
        }

        // Electrons outside the noble-gas core (filled d shells count as core in the p-block), for bookkeeping only.
        public static int ValenceElectrons(Element element)
        {
            var row = Get(element);
            if (row.Family == Family.NobleGas) return row.Period == 1 ? 2 : 8;
            if (row.Group == 0) return row.AtomicNumber - (row.Period == 6 ? 54 : 86);
            return row.Group >= 13 ? row.Group - 10 : row.Group;
        }

        // Covalent connections of a neutral atom under the octet rule by group (CHEM06): 13: 3, 14: 4, 15: 3, 16: 2, 17: 1.
        public static int OctetConnections(Element element)
        {
            int group = Get(element).Group;
            return group == 1 ? 1 : group == 13 ? 3 : group >= 14 && group <= 17 ? 18 - group : 0;
        }

        static Row Get(Element element) =>
            Rows.TryGetValue(element, out var row) ? row : throw new ArgumentOutOfRangeException(nameof(element));

        static readonly Dictionary<Element, Row> Rows = new Dictionary<Element, Row>
        {
            [Element.H] = new Row(1, 1, 1, Family.Covalent, new int[] { }),
            [Element.He] = new Row(2, 1, 18, Family.NobleGas, new int[] { }),
            [Element.Li] = new Row(3, 2, 1, Family.Metal, new int[] { }),
            [Element.Be] = new Row(4, 2, 2, Family.Metal, new int[] { 2 }),
            [Element.B] = new Row(5, 2, 13, Family.Covalent, new int[] { }),
            [Element.C] = new Row(6, 2, 14, Family.Covalent, new int[] { }),
            [Element.N] = new Row(7, 2, 15, Family.Covalent, new int[] { }),
            [Element.O] = new Row(8, 2, 16, Family.Covalent, new int[] { }),
            [Element.F] = new Row(9, 2, 17, Family.Covalent, new int[] { }),
            [Element.Ne] = new Row(10, 2, 18, Family.NobleGas, new int[] { }),
            [Element.Na] = new Row(11, 3, 1, Family.Metal, new int[] { }),
            [Element.Mg] = new Row(12, 3, 2, Family.Metal, new int[] { }),
            [Element.Al] = new Row(13, 3, 13, Family.Metal, new int[] { }),
            [Element.Si] = new Row(14, 3, 14, Family.Covalent, new int[] { }),
            [Element.P] = new Row(15, 3, 15, Family.Covalent, new int[] { }),
            [Element.S] = new Row(16, 3, 16, Family.Covalent, new int[] { }),
            [Element.Cl] = new Row(17, 3, 17, Family.Covalent, new int[] { }),
            [Element.Ar] = new Row(18, 3, 18, Family.NobleGas, new int[] { }),
            [Element.K] = new Row(19, 4, 1, Family.Metal, new int[] { }),
            [Element.Ca] = new Row(20, 4, 2, Family.Metal, new int[] { 2 }),
            [Element.Sc] = new Row(21, 4, 3, Family.Metal, new int[] { 3 }),
            [Element.Ti] = new Row(22, 4, 4, Family.Metal, new int[] { 4, 3, 2 }),
            [Element.V] = new Row(23, 4, 5, Family.Metal, new int[] { 5, 4, 3, 2 }),
            [Element.Cr] = new Row(24, 4, 6, Family.Metal, new int[] { 6, 3, 2 }),
            [Element.Mn] = new Row(25, 4, 7, Family.Metal, new int[] { 4, 3, 2 }),
            [Element.Fe] = new Row(26, 4, 8, Family.Metal, new int[] { 3, 2 }),
            [Element.Co] = new Row(27, 4, 9, Family.Metal, new int[] { 3, 2 }),
            [Element.Ni] = new Row(28, 4, 10, Family.Metal, new int[] { 3, 2 }),
            [Element.Cu] = new Row(29, 4, 11, Family.Metal, new int[] { 2, 1 }),
            [Element.Zn] = new Row(30, 4, 12, Family.Metal, new int[] { 2 }),
            [Element.Ga] = new Row(31, 4, 13, Family.Metal, new int[] { 3 }),
            [Element.Ge] = new Row(32, 4, 14, Family.Covalent, new int[] { }),
            [Element.As] = new Row(33, 4, 15, Family.Covalent, new int[] { }),
            [Element.Se] = new Row(34, 4, 16, Family.Covalent, new int[] { }),
            [Element.Br] = new Row(35, 4, 17, Family.Covalent, new int[] { }),
            [Element.Kr] = new Row(36, 4, 18, Family.NobleGas, new int[] { }),
            [Element.Rb] = new Row(37, 5, 1, Family.Metal, new int[] { 1 }),
            [Element.Sr] = new Row(38, 5, 2, Family.Metal, new int[] { 2 }),
            [Element.Y] = new Row(39, 5, 3, Family.Metal, new int[] { 3 }),
            [Element.Zr] = new Row(40, 5, 4, Family.Metal, new int[] { 4 }),
            [Element.Nb] = new Row(41, 5, 5, Family.Metal, new int[] { 5, 3 }),
            [Element.Mo] = new Row(42, 5, 6, Family.Metal, new int[] { 6 }),
            [Element.Tc] = new Row(43, 5, 7, Family.Metal, new int[] { 6, 4 }),
            [Element.Ru] = new Row(44, 5, 8, Family.Metal, new int[] { 3 }),
            [Element.Rh] = new Row(45, 5, 9, Family.Metal, new int[] { 3 }),
            [Element.Pd] = new Row(46, 5, 10, Family.Metal, new int[] { 3, 2 }),
            [Element.Ag] = new Row(47, 5, 11, Family.Metal, new int[] { 1 }),
            [Element.Cd] = new Row(48, 5, 12, Family.Metal, new int[] { 2 }),
            [Element.In] = new Row(49, 5, 13, Family.Metal, new int[] { 3 }),
            [Element.Sn] = new Row(50, 5, 14, Family.Metal, new int[] { 4, 2 }),
            [Element.Sb] = new Row(51, 5, 15, Family.Covalent, new int[] { }),
            [Element.Te] = new Row(52, 5, 16, Family.Covalent, new int[] { }),
            [Element.I] = new Row(53, 5, 17, Family.Covalent, new int[] { }),
            [Element.Xe] = new Row(54, 5, 18, Family.NobleGas, new int[] { }),
            [Element.Cs] = new Row(55, 6, 1, Family.Metal, new int[] { 1 }),
            [Element.Ba] = new Row(56, 6, 2, Family.Metal, new int[] { 2 }),
            [Element.La] = new Row(57, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Ce] = new Row(58, 6, 0, Family.Metal, new int[] { 4, 3 }),
            [Element.Pr] = new Row(59, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Nd] = new Row(60, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Pm] = new Row(61, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Sm] = new Row(62, 6, 0, Family.Metal, new int[] { 3, 2 }),
            [Element.Eu] = new Row(63, 6, 0, Family.Metal, new int[] { 3, 2 }),
            [Element.Gd] = new Row(64, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Tb] = new Row(65, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Dy] = new Row(66, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Ho] = new Row(67, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Er] = new Row(68, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Tm] = new Row(69, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Yb] = new Row(70, 6, 0, Family.Metal, new int[] { 3, 2 }),
            [Element.Lu] = new Row(71, 6, 0, Family.Metal, new int[] { 3 }),
            [Element.Hf] = new Row(72, 6, 4, Family.Metal, new int[] { 4 }),
            [Element.Ta] = new Row(73, 6, 5, Family.Metal, new int[] { 5 }),
            [Element.W] = new Row(74, 6, 6, Family.Metal, new int[] { 6 }),
            [Element.Re] = new Row(75, 6, 7, Family.Metal, new int[] { 6, 4 }),
            [Element.Os] = new Row(76, 6, 8, Family.Metal, new int[] { 4, 3 }),
            [Element.Ir] = new Row(77, 6, 9, Family.Metal, new int[] { 4, 3 }),
            [Element.Pt] = new Row(78, 6, 10, Family.Metal, new int[] { 4, 2 }),
            [Element.Au] = new Row(79, 6, 11, Family.Metal, new int[] { 3, 1 }),
            [Element.Hg] = new Row(80, 6, 12, Family.Metal, new int[] { 2, 1 }),
            [Element.Tl] = new Row(81, 6, 13, Family.Metal, new int[] { 3, 1 }),
            [Element.Pb] = new Row(82, 6, 14, Family.Metal, new int[] { 4, 2 }),
            [Element.Bi] = new Row(83, 6, 15, Family.Metal, new int[] { 5, 3 }),
            [Element.Po] = new Row(84, 6, 16, Family.Covalent, new int[] { }),
            [Element.At] = new Row(85, 6, 17, Family.Covalent, new int[] { }),
            [Element.Rn] = new Row(86, 6, 18, Family.NobleGas, new int[] { }),
            [Element.Fr] = new Row(87, 7, 1, Family.Metal, new int[] { 1 }),
            [Element.Ra] = new Row(88, 7, 2, Family.Metal, new int[] { 2 }),
            [Element.Ac] = new Row(89, 7, 0, Family.Metal, new int[] { 3 }),
            [Element.Th] = new Row(90, 7, 0, Family.Metal, new int[] { 4 }),
            [Element.Pa] = new Row(91, 7, 0, Family.Metal, new int[] { 5, 4 }),
            [Element.U] = new Row(92, 7, 0, Family.Metal, new int[] { 6, 5, 4, 3 }),
            [Element.Np] = new Row(93, 7, 0, Family.Metal, new int[] { 6, 5, 4, 3 }),
            [Element.Pu] = new Row(94, 7, 0, Family.Metal, new int[] { 6, 5, 4, 3 }),
            [Element.Am] = new Row(95, 7, 0, Family.Metal, new int[] { 6, 5, 4, 3 }),
            [Element.Cm] = new Row(96, 7, 0, Family.Metal, new int[] { 3 }),
            [Element.Bk] = new Row(97, 7, 0, Family.Metal, new int[] { 4, 3 }),
            [Element.Cf] = new Row(98, 7, 0, Family.Metal, new int[] { 3 }),
            [Element.Es] = new Row(99, 7, 0, Family.Metal, new int[] { 3 }),
            [Element.Fm] = new Row(100, 7, 0, Family.Metal, new int[] { 3 }),
            [Element.Md] = new Row(101, 7, 0, Family.Metal, new int[] { 3, 2 }),
            [Element.No] = new Row(102, 7, 0, Family.Metal, new int[] { 3, 2 }),
            [Element.Lr] = new Row(103, 7, 0, Family.Metal, new int[] { 3 }),
            [Element.Rf] = new Row(104, 7, 4, Family.Metal, new int[] { 4 }),
            [Element.Db] = new Row(105, 7, 5, Family.Metal, new int[] { 5, 4, 3 }),
            [Element.Sg] = new Row(106, 7, 6, Family.Metal, new int[] { 6, 5, 4, 3 }),
            [Element.Bh] = new Row(107, 7, 7, Family.Metal, new int[] { 5, 4, 3 }),
            [Element.Hs] = new Row(108, 7, 8, Family.Metal, new int[] { 6, 5, 4, 3, 2 }),
            [Element.Mt] = new Row(109, 7, 9, Family.Metal, new int[] { 6, 4, 3, 1 }),
            [Element.Ds] = new Row(110, 7, 10, Family.Metal, new int[] { 6, 4, 2 }),
            [Element.Rg] = new Row(111, 7, 11, Family.Metal, new int[] { 5, 3, 1 }),
            [Element.Cn] = new Row(112, 7, 12, Family.Metal, new int[] { 2, 1 }),
            [Element.Nh] = new Row(113, 7, 13, Family.Metal, new int[] { }),
            [Element.Fl] = new Row(114, 7, 14, Family.Metal, new int[] { 4, 2 }),
            [Element.Mc] = new Row(115, 7, 15, Family.Metal, new int[] { 3, 1 }),
            [Element.Lv] = new Row(116, 7, 16, Family.Metal, new int[] { 4, 2 }),
            [Element.Ts] = new Row(117, 7, 17, Family.Covalent, new int[] { }),
            [Element.Og] = new Row(118, 7, 18, Family.NobleGas, new int[] { }),
        };
    }
}
