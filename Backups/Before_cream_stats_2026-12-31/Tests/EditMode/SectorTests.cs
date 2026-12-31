using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The sectors of Pine Valley: every town lies in one, each leans to one way of playing, and none has it all.</summary>
    public sealed class SectorTests
    {
        private static readonly Dictionary<string, TownService[]> Wants = new Dictionary<string, TownService[]>
        {
            ["freight"] = new[] { TownService.BulkFreight, TownService.MixedGoods },
            ["city"] = new[] { TownService.CommuterRuns },
            ["tour"] = new[] { TownService.NightTrains, TownService.Sightseeing, TownService.FirstClass },
            ["valley"] = new[] { TownService.Liquids, TownService.Valuables, TownService.FragileGoods },
        };

        private static List<T> All<T>() where T : Object => AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project/Data" })
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).ToList();

        /// <summary>The build a town suits: the one that brings what it asks for first.</summary>
        private static string PathOf(StationDef s) => Wants.First(w => w.Value.Contains(s.Services[0])).Key;

        [Test]
        public void EveryTownLiesInASectorOfItsRegion()
        {
            foreach (StationDef s in All<StationDef>())
            {
                Assert.IsNotNull(s.Sector, $"{s.Id} has no sector");
                Assert.AreSame(s.Region, s.Sector.Region, s.Id);
            }
            foreach (SectorDef sector in All<SectorDef>())
                Assert.GreaterOrEqual(All<StationDef>().Count(s => s.Sector == sector), 4, sector.Id);
        }

        [Test]
        public void EachSectorLeansToItsBuild_ButHasOtherTownsToo()
        {
            foreach (SectorDef sector in All<SectorDef>())
            {
                List<string> paths = All<StationDef>().Where(s => s.Sector == sector).Select(PathOf).ToList();
                int own = paths.Count(p => p == sector.LeansTo);
                Assert.IsFalse(paths.GroupBy(p => p).Any(g => g.Count() > own), $"{sector.Id} leans elsewhere: {string.Join(", ", paths)}");
                Assert.GreaterOrEqual(paths.Distinct().Count(), 3, $"{sector.Id} is only good for {string.Join(", ", paths.Distinct())}");
            }
        }

        [Test]
        public void EveryBuildFindsItsTownsInSeveralSectors()
        {
            foreach (string path in Wants.Keys)
            {
                List<StationDef> towns = All<StationDef>().Where(s => PathOf(s) == path).ToList();
                Assert.GreaterOrEqual(towns.Count, 4, $"{path} has too few towns");
                Assert.GreaterOrEqual(towns.Select(s => s.Sector).Distinct().Count(), 3, $"{path} never has to leave its sector");
            }
        }
    }
}
