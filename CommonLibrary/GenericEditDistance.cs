using System;
using System.Collections.Generic;
using System.Text;
using static CommonLibrary.GenericEditDistance;

namespace CommonLibrary
{
    /// <summary>
    /// Implementace Levenshteinovy vzdálenosti pro libovolné abstraktní řetězce, tj. nejen text.
    /// Využívá se pro porovnávání posloupností zastávek a generování LJŘ.
    /// </summary>
    public class GenericEditDistance
    {
        /// <summary>
        /// Povolené editační operace při výpočtu editační vzdálenosti.
        /// </summary>
        public enum AllowedOps
        {
            /// <summary>
            /// Všechny operace - přidání a odstranění znaku, výměna.
            /// Jakákoliv operace má cenu 1.
            /// </summary>
            All,
            /// <summary>
            /// Je povoleno pouze přidání a odstranění znaku. Výměna
            /// je považována za dvě operace (odstranění a přidání),
            /// má tedy dvojnásobnou cenu.
            /// </summary>
            NoSubstitution
        }

        /// <summary>
        /// Základní třída pro editační operace.
        /// Je omezena na 3 podtřídy:
        /// <see cref="InsertOp{T}"/>
        /// <see cref="DeleteOp{T}"/>
        /// <see cref="SubstituteOp{T}"/>
        /// </summary>
        /// <typeparam name="T">Druh vloženého prvku. Při použití mezi dvěma různými typy řetězců se používá typ cílového řetězce.</typeparam>
        public abstract class EditOp<T>
        {
            /// <summary>
            /// Pozice, kde se operace provádí. Index je počítán ze stavu po provedení všech předchozích operací.
            /// Např. Delete třikrát za sebou na stejné pozici 0 odstraní postupně znaky 0, 1 a 2 původního řetězce.
            /// </summary>
            public int Index { get; set; }

            private protected EditOp(int index)
            {
                Index = index;
            }
        }

        /// <summary>
        /// Operace vložení znaku.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        public sealed class InsertOp<T> : EditOp<T>
        {
            /// <summary>
            /// Vložený znak.
            /// </summary>
            public T Value { get; }
            public InsertOp(int index, T value)
                : base(index)
            {
                Value = value;
            }
        }

        /// <summary>
        /// Operace odstranění znaku.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        public sealed class DeleteOp<T> : EditOp<T>
        {
            public DeleteOp(int index) : base(index)
            {
            }
        }

        /// <summary>
        /// Operace nahrazení znaku za jiný. Je-li při výpočtu tato operace zakázána,
        /// je garantováno, že nebude součástí výstupu a místo toho bude nahrazena
        /// dvěma operacemi Delete a Insert.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        public sealed class SubstituteOp<T> : EditOp<T>
        {
            /// <summary>
            /// Nový znak po nahrazení.
            /// </summary>
            public T Value { get; }
            public SubstituteOp(int index, T value)
                : base(index)
            {
                Value = value;
            }
        }

        /// <summary>
        /// Spočítá editační vzdálenost mezi dvěma posloupnostmi téhož typu.
        /// </summary>
        /// <typeparam name="A">Druh prvku v posloupnosti.</typeparam>
        /// <param name="source">Původní posloupnost.</param>
        /// <param name="target">Cílová posloupnost.</param>
        /// <param name="ops">Povolené operace.</param>
        /// <returns>Počet editačních operací</returns>
        public static int Levenshtein<A>(IList<A> source, IList<A> target, AllowedOps ops = AllowedOps.All)
        {
            return LevenshteinWrapper(source, target, (a, b) => Object.Equals(a, b), ops);
        }

        /// <summary>
        /// Spočítá editační vzdálenost mezi dvěma posloupnostmi různých typů.
        /// Při porovnávání je rozhodující funkce equal, která určuje, zda jsou dva prvky stejné.
        /// Pro úspěšnou editaci není nutné, aby se všechny prvky transformovaly na druhý typ
        /// (pak by byla editace triviální - odstranily by se všechny původní prvky a vložily všechny nové),
        /// nýbrž aby se editovaná posloupnost shodovala s cílovou posloupností v každém znaku podle
        /// této zadané funkce.
        /// </summary>
        /// <typeparam name="A">Druh prvku v původní posloupnosti.</typeparam>
        /// <typeparam name="B">Druh prvku v cílové posloupnosti.</typeparam>
        /// <param name="source">Původní posloupnost.</param>
        /// <param name="target">Cílová posloupnost.</param>
        /// <param name="equal">Funkce pro porovnání prvků.</param>
        /// <param name="ops">Povolené operace.</param>
        /// <returns>Počet editačních operací</returns>
        public static int Levenshtein<A, B>(IList<A> source, IList<B> target, Func<A, B, bool> equal, AllowedOps ops = AllowedOps.All)
        {
            return LevenshteinWrapper(source, target, equal, ops);
        }

        /// <summary>
        /// Obal kolem LevenshteinKernel, který se postará o volání s optimálním pořadím parametrů.
        /// </summary>
        private static int LevenshteinWrapper<A, B>(IList<A> source, IList<B> target, Func<A, B, bool> equal, AllowedOps ops)
        {
            if (source.Count >= target.Count)
            {
                return LevenshteinKernel(source, target, equal, ops);
            }
            else
            {
                return LevenshteinKernel(target, source, (right, left) => equal(left, right), ops);
            }
        }

        /// <summary>
        /// Optimalizovaná implementace Levenshteinovy vzdálenosti pro O(n*m) čas a O(min(n,m)) paměť.
        /// Je doporučeno předat do parametrů longSeq a shortSeq posloupnosti tak, aby longSeq.Count >= shortSeq.Count,
        /// neboť se tím minimalizuje paměťová náročnost (řádek pracovní paměti bude mít šírku dle kratší posloupnosti).
        /// O automatické provedení tohoto kroku se stará <see cref="LevenshteinWrapper"/>.
        /// </summary>
        /// <typeparam name="A">Druh prvku v delší posloupnosti.</typeparam>
        /// <typeparam name="B">Druh prvku v kratší posloupnosti.</typeparam>
        /// <param name="longSeq">Delší posloupnost.</param>
        /// <param name="shortSeq">Kratší posloupnost.</param>
        /// <param name="equal">Porovnávací funkce.</param>
        /// <param name="ops">Povolené operace.</param>
        /// <returns>Editační vzdálenost.</returns>
        private static int LevenshteinKernel<A, B>(
            IList<A> longSeq,
            IList<B> shortSeq,
            Func<A, B, bool> equal,
            AllowedOps ops
        )
        {
            int[] prev = new int[shortSeq.Count + 1];
            int[] curr = new int[shortSeq.Count + 1];

            for (int j = 0; j <= shortSeq.Count; j++)
            {
                prev[j] = j;
            }

            // dvojnásobná cena za subtituci, pokud je zakázána (1 insert + 1 delete)
            int substitutionCost = ops != AllowedOps.NoSubstitution ? 1 : 2;

            for (int i = 1; i <= longSeq.Count; i++)
            {
                curr[0] = i;

                A a = longSeq[i - 1];

                for (int j = 1; j <= shortSeq.Count; j++)
                {
                    int cost = equal(a, shortSeq[j - 1])
                        ? 0
                        : substitutionCost;

                    curr[j] = Math.Min(
                        Math.Min(
                            curr[j - 1] + 1, // vložení znaku
                            prev[j] + 1 // výmaz znaku
                        ),
                        prev[j - 1] + cost // nahrazení znaku, nebo ponechání (nulová cena)
                    );
                }

                int[] tmp = prev;
                prev = curr;
                curr = tmp;
            }

            return prev[shortSeq.Count];
        }

        /// <summary>
        /// Spočítá nutné editační operace k transformaci jedné posloupnosti na jinou téhož typu.
        /// </summary>
        /// <typeparam name="A">Druh prvků v posloupnosti</typeparam>
        /// <param name="source">Zdrojová posloupnost</param>
        /// <param name="target">Cílová posloupnost</param>
        /// <param name="ops">Povolené editační operace</param>
        /// <returns>Seznam editačních operací, jejichý postupným provedením nad zdrojovou posloupností se vytvoří cílová posloupnost.</returns>
        public static List<EditOp<A>> LevenshteinEdits<A>(IList<A> source, IList<A> target, AllowedOps ops = AllowedOps.All)
        {
            return LevenshteinEditsKernel(source, target, (a, b) => Object.Equals(a, b), ops);
        }

        /// <summary>
        /// Spočítá nutné editační operace k transformaci jedné posloupnosti na jinou, která může
        /// být odlišného typu.
        /// </summary>
        /// <typeparam name="A">Druh prvku v původní posloupnosti.</typeparam>
        /// <typeparam name="B">Druh prvku v cílové posloupnosti.</typeparam>
        /// <param name="source">Původní posloupnost.</param>
        /// <param name="target">Cílová posloupnost.</param>
        /// <param name="equal">Funkce pro porovnání prvků.</param>
        /// <param name="ops">Povolené operace.</param>
        /// <returns>Počet editačních operací</returns>
        public static List<EditOp<B>> LevenshteinEdits<A, B>(IList<A> source, IList<B> target, Func<A, B, bool> equal, AllowedOps ops = AllowedOps.All)
        {
            return LevenshteinEditsKernel(source, target, equal, ops);
        }

        private const byte OP_KEEP = 0;
        private const byte OP_INS = 1;
        private const byte OP_DEL = 2;
        private const byte OP_SUBST = 3;

        private static readonly byte[] OP_ALL = new byte[] { OP_KEEP, OP_INS, OP_DEL, OP_SUBST };

        // predecessor positions in DP table depending on which op was the best one
        private static readonly sbyte[] OP_SHIFT_X = { -1, 0, -1, -1 };
        private static readonly sbyte[] OP_SHIFT_Y = { -1, -1, 0, -1 };
        private static readonly byte[] OP_COSTS = { 0, 1, 1, 1 };

        /// <summary>
        /// Výpočet editačních operací. Tento algoritmus používá O(n^2) paměti na rozdíl od jednoduššího
        /// algoritmu sloužícího pouze k získání vzdálenosti.
        /// </summary>
        private static List<EditOp<B>> LevenshteinEditsKernel<A, B>(
            IList<A> source,
            IList<B> target,
            Func<A, B, bool> equal,
            AllowedOps ops
        )
        {
            int[,] dp = new int[source.Count + 1, target.Count + 1];
            byte[,] opHistory = new byte[source.Count + 1, target.Count + 1];

            for (int i = 0; i <= source.Count; i++)
            {
                dp[i, 0] = i;
                opHistory[i, 0] = OP_DEL;
            }
            for (int j = 0; j <= target.Count; j++)
            {
                dp[0, j] = j;
                opHistory[0, j] = OP_INS;
            }

            for (int i = 1; i <= source.Count; i++)
            {
                A a = source[i - 1];

                for (int j = 1; j <= target.Count; j++)
                {
                    bool eq = equal(a, target[j - 1]);

                    int bestCost = int.MaxValue;
                    byte bestOp = 0;

                    foreach (byte checkOp in OP_ALL)
                    {
                        if (checkOp == OP_KEEP && !eq)
                        {
                            continue;
                        }
                        if (checkOp == OP_SUBST && eq)
                        {
                            // pokud je eq true, pak bude KEEP vždy lepší než SUBST, takže to přeskočíme
                            continue;
                        }
                        int cost = dp[i + OP_SHIFT_X[checkOp], j + OP_SHIFT_Y[checkOp]] + OP_COSTS[checkOp];
                        if (checkOp == OP_SUBST && ops == AllowedOps.NoSubstitution)
                        {
                            ++cost; // 1 subst -> add + remove
                        }
                        if (cost < bestCost)
                        {
                            bestCost = cost;
                            bestOp = checkOp;
                        }
                    }

                    dp[i, j] = bestCost;
                    opHistory[i, j] = bestOp;
                }
            }

            List<EditOp<B>> edits = new List<EditOp<B>>(target.Count);

            for (int i = source.Count, j = target.Count; i > 0 || j > 0;)
            {
                byte bestOp = opHistory[i, j];
                switch (bestOp)
                {
                    case OP_INS:
                        edits.Add(new InsertOp<B>(i, target[j - 1]));
                        break;
                    case OP_DEL:
                        edits.Add(new DeleteOp<B>(i - 1));
                        break;
                    case OP_KEEP: break;
                    case OP_SUBST:
                        if (ops != AllowedOps.NoSubstitution)
                        {
                            edits.Add(new SubstituteOp<B>(i - 1, target[j - 1]));
                        }
                        else
                        {
                            edits.Add(new DeleteOp<B>(i - 1));
                            edits.Add(new InsertOp<B>(i - 1, target[j - 1]));
                        }
                        break;
                }
                i += OP_SHIFT_X[bestOp];
                j += OP_SHIFT_Y[bestOp];
            }

            edits.TrimExcess();
            edits.Reverse();

            // offsety výše jsou z aplikace pozpátku, tady je přeložíme na aplikaci pěkně po sobě odleva
            int curOffset = 0;

            foreach (EditOp<B> edit in edits)
            {
                edit.Index += curOffset;
                if (edit is InsertOp<B>)
                {
                    ++curOffset;
                }
                else if (edit is DeleteOp<B>)
                {
                    --curOffset;
                }
            }

            return edits;
        }
    }
}
