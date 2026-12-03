using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Core.QueryPlayground;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NineTapTour.IntegrationTests
{
    /// <summary>
    /// Runs playground queries against the seeded LocalDB catalog so every condition,
    /// sort and data set is checked to translate to SQL.
    /// </summary>
    [TestClass]
    public class QueryPlaygroundServiceTests
    {
        private static QueryPlaygroundService CreateService(string savedPath = null) =>
            new(TestDatabase.DbFactory, savedPath ?? Path.Combine(Path.GetTempPath(), $"NineTapSaved_{Guid.NewGuid():N}.json"));

        [TestMethod]
        public void Examples_RunAgainstTheDatabase()
        {
            QueryPlaygroundService service = CreateService();

            foreach (PlaygroundQuery example in service.Examples)
            {
                PlaygroundResult result = service.Run(example);
                Assert.IsTrue(result.Succeeded, $"{example.Name}: {result.Error}");
            }
        }

        [TestMethod]
        public void EveryOperator_TranslatesToSql()
        {
            QueryPlaygroundService service = CreateService();

            foreach (PlaygroundSource source in PlaygroundSources.All)
            {
                foreach (PlaygroundField field in source.Fields)
                {
                    foreach (PlaygroundOperator op in PlaygroundEngine.AllowedOperators(field.Type))
                    {
                        string value = field.Type switch
                        {
                            PlaygroundFieldType.Text => "a",
                            PlaygroundFieldType.Date => "1/1/2020",
                            PlaygroundFieldType.YesNo => "Yes",
                            _ => "100"
                        };
                        PlaygroundQuery query = new()
                        {
                            Source = source.Name,
                            Filters = [new() { Field = field.Key, Operator = op, Value = value }],
                            SortBy = field.Key,
                            Top = 5,
                        };

                        PlaygroundResult result = service.Run(query);
                        Assert.IsTrue(result.Succeeded, $"{source.Name}.{field.Label} {op}: {result.Error}");
                    }
                }
            }
        }

        [TestMethod]
        public void Entries_ScratchPinsSkipUntickedGames()
        {
            QueryPlaygroundService service = CreateService();

            PlaygroundResult result = service.Run(new PlaygroundQuery
            {
                Source = PlaygroundSources.EntriesName,
                Totals =
                [
                    new() { Function = PlaygroundTotalFunction.Sum, Field = nameof(EntryRow.ScratchPins) },
                    new() { Function = PlaygroundTotalFunction.Sum, Field = nameof(EntryRow.GamesBowled) },
                ],
            });

            Assert.IsTrue(result.Succeeded, result.Error);
            using var db = TestDatabase.DbFactory.CreateDbContext();
            List<Core.Entities.Game> games = [.. db.Participants.Select(p => p.Game)];
            Assert.AreEqual((decimal)games.Sum(g => g.ScratchTotal), result.Table.Rows[0]["Total Scratch Pins"]);
            Assert.AreEqual((decimal)games.Sum(g => g.GamesPlayed), result.Table.Rows[0]["Total Games Bowled"]);
        }

        [TestMethod]
        public void SavedReports_RoundTrip()
        {
            string path = Path.Combine(Path.GetTempPath(), $"NineTapSaved_{Guid.NewGuid():N}", "saved.json");
            try
            {
                QueryPlaygroundService service = CreateService(path);
                PlaygroundQuery query = service.Examples[0];
                query = new PlaygroundQuery
                {
                    Name = "Mine",
                    Source = query.Source,
                    Filters = query.Filters,
                    GroupBy = query.GroupBy,
                    Totals = query.Totals,
                    SortBy = query.SortBy,
                    SortDescending = true,
                    Top = 10,
                };

                service.Save(query);
                service.Save(query);
                List<PlaygroundQuery> saved = service.LoadSaved();

                Assert.AreEqual(1, saved.Count, "saving under the same name replaces it");
                Assert.AreEqual("Mine", saved[0].Name);
                Assert.AreEqual(PlaygroundTotalFunction.Sum, saved[0].Totals[0].Function);
                Assert.AreEqual(10, saved[0].Top);

                service.DeleteSaved("mine");
                Assert.AreEqual(0, service.LoadSaved().Count);
            }
            finally
            {
                Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
            }
        }
    }
}
