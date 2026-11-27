using CommonLibrary;
using GtfsModel;
using GtfsModel.Enumerations;
using GtfsModel.Extended;
using System;
using System.Collections.Generic;
using System.Linq;
using static CommonLibrary.GenericEditDistance;

namespace GtfsProcessor
{
    class RouteStopsGenerator
    {
        public IEnumerable<RouteStop> Generate(IEnumerable<Route> routes)
        {
            foreach (var route in routes)
            {
                var stopsOrderedInbound = GenerateStopListForRouteDirection(route, Direction.Inbound);
                foreach (var stop in stopsOrderedInbound)
                    yield return stop;

                var stopsOrderedOutbound = GenerateStopListForRouteDirection(route, Direction.Outbound);
                foreach (var stop in stopsOrderedOutbound)
                    yield return stop;
            }
        }

        private IEnumerable<RouteStop> GenerateStopListForRouteDirection(Route route, Direction direction)
        {
            // TODO
            // vytvořit seznam zastávek pro linku (v daném směru) agregací z tras spojů
            //  - seznam spojů v daném směru vyjma výjimečných => route.Trips.Where(t => t.DirectionId == direction && !t.IsExceptional)
            //  - veřejné zastávky každého tripu => trip.StopTimes.Where(st => st.IsPublic)
            //
            // .. výsledný sled zastávek by měl popisovat trasu linky
            //    možno použít topologické uspořádání, je však nutné vyrovnat se s cykly, kdy jedem bus může jet A - B - C - D a druhý A - C - B - D
            //      (buď zastávky opakovat, anebo zvolit jedno pořadí)

            // nová implementace se s tímto vypořádá za pomoci aproximačního algoritmu na problém nejkratšího společného nadřetězce.
            // - nejprve se vybere nejdelší trip jako základní trasa
            // - následně se do trasy přidávají tripy, které jsou k aktuální zastřešující trase nejblíže dle editační vzdálenosti
            // - po finalizaci se zastávky přeuspořádají tak, aby geograficky blízké označníky byly co nejblíže u sebe, je-li to možné
            //   za zachování topologie sledů zastávek
            //
            // výsledek je podobný linkovým JŘ z CIS, občas lepší, občas horší. pro pobavení viz linku 823460 nebo MHD Bílina.

            LevenshteinRouteMultiplexer muxer = new LevenshteinRouteMultiplexer();

            foreach (Trip trip in route.Trips)
            {
                if (trip.DirectionId == direction && !trip.IsExceptional)
                {
                    muxer.RegisterRoute(trip.PublicStopTimes.Select(st => st.Stop).ToList());
                }
            }

            return muxer.Multiplex().Select((st, i) => new RouteStop()
            {
                RouteId = route.GtfsId,
                DirectionId = direction,
                StopId = st.GtfsId,
                StopSequence = i + 1,
            });
        }
    }

    class LevenshteinRouteMultiplexer
    {

        private ISet<List<Stop>> PossibleRoutes = new HashSet<List<Stop>>();

        private List<Stop> Mux = new List<Stop>();
        private List<List<Stop>> RoutesForMuxing = new List<List<Stop>>();
        private List<int[]> RoutesToMuxMapping = new List<int[]>();

        /// <summary>
        /// Zaregistruje trasu pro multiplexaci. Po registraci a multiplexaci
        /// je garantováno, že tuto trasu bude možné napárovat na výsledný JŘ.
        /// </summary>
        /// <param name="route"></param>
        public void RegisterRoute(List<Stop> route)
        {
            PossibleRoutes.Add(route);
        }

        /// <summary>
        /// Vytvoří agregovaný JŘ jako posloupnost zastávek. Posloupnost
        /// může obsahovat cykly a zopakované označníky.
        /// </summary>
        /// <returns></returns>
        public List<Stop> Multiplex()
        {
            List<Stop> current = new List<Stop>();

            ISet<List<Stop>> pending = new HashSet<List<Stop>>(PossibleRoutes);

            while (pending.Count > 0)
            {
                List<Stop> toAdd = SelectBestRouteForMerge(current, pending);
                EditAddRoute(toAdd, current);
                pending.Remove(toAdd);
            }

            Mux = current;

            BuildMuxMapping();
            TryShiftBackward();

            return Mux;
        }

        private List<Stop> SelectBestRouteForMerge(IList<Stop> current, ICollection<List<Stop>> options)
        {
            int bestScore = int.MaxValue;
            List<Stop> bestRoute = null;

            foreach (var option in options)
            {
                int score;
                if (current.Count == 0)
                {
                    // zacneme s nejdelsi trasou
                    score = -option.Count;
                }
                else
                {
                    // dale bereme hladove nejblizsi
                    score = GenericEditDistance.Levenshtein(current, option, GenericEditDistance.AllowedOps.NoSubstitution);
                }
                if (score < bestScore)
                {
                    bestScore = score;
                    bestRoute = option;
                }
            }
            return bestRoute;
        }

        /// <summary>
        /// Sloučí jednu trasu do jiné za pomoci optimálního počtu operací.
        /// Tyto operace budou určeny backtrackingem z editační vzdálenosti.
        /// </summary>
        /// <param name="src">Trasa, kterou budeme slučovat</param>
        /// <param name="dst">Cílová trasa, kam se má sloučit</param>
        private void EditAddRoute(List<Stop> src, List<Stop> dst)
        {
            if (dst.Count == 0)
            {
                dst.AddRange(src);
                return;
            }
            // chceme vedet, co musime udelat s aktualnim JR, aby se do nej pridaly nove zastavky, proto dst -> src
            var edits = GenericEditDistance.LevenshteinEdits(dst, src, GenericEditDistance.AllowedOps.NoSubstitution);

            int transOffset = 0;
            foreach (EditOp<Stop> edit in edits)
            {
                if (edit is GenericEditDistance.InsertOp<Stop> ins)
                {
                    dst.Insert(ins.Index + transOffset, ins.Value);
                }
                else
                {
                    // ve vystupu nic nemazeme, takze jen posuneme index, na kterem budeme provadet upravy,
                    // aby se edity, ktere jsou relativni k indexu z levenshteina, prelozily do indexu bez remove
                    // operaci. bude to fungovat protoze edity z levenshteina jsou serazene zleva doprava a indexy
                    // neklesaji.
                    ++transOffset;
                }
            }
        }

        private void BuildMuxMapping()
        {
            RoutesForMuxing = new List<List<Stop>>(PossibleRoutes);
            RoutesToMuxMapping = new List<int[]>();
            foreach (List<Stop> muxRoute in RoutesForMuxing)
            {
                RoutesToMuxMapping.Add(MapRouteToMux(muxRoute));
            }
        }

        /// <summary>
        /// Vrátí indexy vstupních zastávek napárované na agregovaný jízdní řád.
        /// Též známé jako "tarifní čísla" v LJŘ z CIS. Jsou číslované od nuly.
        /// Párování probíhá hladově, tedy vezmou se zastávky z trasy a hledá se
        /// nejbližší nadřetězec v agregovaném JŘ, berouce první topologicky uplatnitelný
        /// výskyt zastávky jako shodu.
        /// </summary>
        /// <param name="route">Trasa</param>
        /// <returns>Indexy</returns>
        /// <exception cref="ArgumentException">Vyhodí chybu, pokud trasa není podtrasou agregovaného JŘ. To se může stát pouze pokud na ní nebylo dříve zavoláno RegisterRoute.</exception>
        public int[] MapRouteToMux(List<Stop> route)
        {
            int[] res = new int[route.Count];
            for (int si = 0, di = 0; si < route.Count; di++)
            {
                if (di >= Mux.Count)
                {
                    throw new ArgumentException("Route " + route + "\nelze spárovat s mux: " + Mux + "\nUkončeno v zastávce: " + route[si] + " index " + si);
                }
                if (Mux[di] == route[si])
                {
                    res[si++] = di;
                }
            }
            return res;
        }

        /// <summary>
        /// Provede přesun zastávky v JŘ na jinou pozici. Jedná se de facto o rotaci segmentu trasy
        /// vymezeného fromIndex a toIndex, např. A-B-C-D-E, ShiftMux(3, 1) => A-D-B-C-E.
        /// Aktuálně je nutné, aby se zastávka posunula na dřívější pozici.
        /// </summary>
        /// <param name="fromIndex"></param>
        /// <param name="toIndex"></param>
        /// <exception cref="NotSupportedException">Pokud fromIndex < toIndex</exception>
        private void ShiftMux(int fromIndex, int toIndex)
        {
            if (fromIndex == toIndex)
            {
                return;
            }
            if (fromIndex < toIndex)
            {
                throw new NotSupportedException("Can only shift backward");
            }
            Stop current = Mux[fromIndex];
            Mux.RemoveAt(fromIndex);
            Mux.Insert(toIndex, current);

            foreach (int[] muxMapping in RoutesToMuxMapping)
            {
                for (int i = 0; i < muxMapping.Length; i++)
                {
                    int cur = muxMapping[i];
                    if (cur == fromIndex)
                    {
                        muxMapping[i] = toIndex;
                    }
                    else if (cur >= toIndex && cur < fromIndex)
                    {
                        // rotate right
                        muxMapping[i] = cur + 1;
                    }
                }
            }
        }

        /// <summary>
        /// Pokusí se přeuspořádat zastávky tak, aby ty, které jsou si geograficky
        /// blízko, byly poblíž sebe i v JŘ. Přeuspořádání současně probíhá pouze v
        /// jednom směru a v jednom průchodu, neboť tento problém nemá jednoznačné řešení
        /// (účelem je, aby byl JŘ čitelnější pro cestující, což se těžko deterministicky definuje).
        /// </summary>
        private void TryShiftBackward()
        {
            for (int srci = 0; srci < Mux.Count; srci++)
            {
                int ngc = FindNextGeographicallyClosest(srci + 1, Mux[srci]);
                if (ngc != -1)
                {
                    int toIndex = FindShiftableIndex(ngc);
                    if (toIndex != -1)
                    {
                        toIndex = Math.Max(srci + 1, toIndex);
                        if (toIndex < ngc)
                        {
                            ShiftMux(ngc, toIndex);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Najde v JŘ index nejbližší zastávky (geograficky), která je
        /// v pořadí za daným indexem.
        /// </summary>
        /// <param name="sinceIndex">První index, na kterém se výsledná zast. může vyskytovat</param>
        /// <param name="relativeTo">Zastávka, od které se měří vzdálenost</param>
        /// <returns>Index příští nejbližší zastávky, nebo -1 pokud žádná neexistuje nebo nemá platné souřadnice</returns>
        private int FindNextGeographicallyClosest(int sinceIndex, Stop relativeTo)
        {
            if (relativeTo.Position == null)
            {
                return -1;
            }

            int bestIndex = -1;
            double bestDistance = double.MaxValue;

            for (int i = sinceIndex; i < Mux.Count; i++)
            {
                Stop other = Mux[i];
                if (other.Position == null)
                {
                    continue;
                }

                double dist = MapFunctions.DistanceMetersExact(
                    relativeTo.Position.GpsLatitude, relativeTo.Position.GpsLongitude,
                    other.Position.GpsLatitude, other.Position.GpsLongitude
                );

                if (dist < bestDistance)
                {
                    bestDistance = dist;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        /// <summary>
        /// Najde nejnižší index, na který je možné zastávku na daném indexu v JŘ přesunout,
        /// aniž by se tím porušila topologie všech zaregistrovaných tras.
        /// </summary>
        /// <param name="from">Index zastávky, kterou chceme přesunout</param>
        /// <returns>Nejnižší index, na který je možné zastávku přesunout, nebo -1 pokud není možné přesunout</returns>
        private int FindShiftableIndex(int from)
        {
            int maxPredecessor = -1;
            foreach (int[] muxed in RoutesToMuxMapping)
            {
                int myMaxPred = -1;
                bool containsFrom = false;
                for (int i = 0; i < muxed.Length; i++)
                {
                    int pred = muxed[i];
                    if (pred < from)
                    {
                        myMaxPred = Math.Max(myMaxPred, pred);
                    }
                    else if (pred == from)
                    {
                        containsFrom = true;
                    }
                }
                // neobsahuje-li trasa zastávku, kterou chceme přesunout, nijak nás neomezuje
                if (containsFrom)
                {
                    // zastávku jde přesunout nejdříve za nejzazšího svého předchůdce napříč všemi reálně projetými trasami
                    maxPredecessor = Math.Max(maxPredecessor, myMaxPred);
                }
            }
            if (maxPredecessor < from - 1)
            {
                return maxPredecessor + 1;
            }
            return -1;
        }
    }
}
