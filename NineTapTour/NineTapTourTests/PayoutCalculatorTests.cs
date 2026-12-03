using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Core.Calculations;
using System.Collections.Generic;
using System.Linq;

namespace NineTapTourTests
{
    [TestClass]
    public class PayoutCalculatorTests
    {
        [TestMethod]
        [DataRow(250, 1100)]
        [DataRow(200, 1100)]
        [DataRow(199, 1050)]
        [DataRow(150, 1050)]
        [DataRow(149, 1000)]
        [DataRow(20, 1000)]
        public void GetFirstPlaceAmount_UsesEntryTiers(int entries, int expected)
        {
            Assert.AreEqual(expected, PayoutCalculator.GetFirstPlaceAmount(entries));
        }

        [TestMethod]
        public void Calculate_TopThreeHalveAndLastPlaceGetsEntryFee()
        {
            PayoutResult result = PayoutCalculator.Calculate(160, 32, 5000);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.AreEqual(1050, result.Amounts[0]);
            Assert.AreEqual(525, result.Amounts[1]);
            Assert.IsTrue(result.Amounts[2] >= 262 && result.Amounts[2] < 300,
                $"about half of $525, plus any leftover dollars: {result.Amounts[2]}");
            Assert.AreEqual(65, result.Amounts[^1]);
        }

        [TestMethod]
        [DataRow(120, 24, 3500)]
        [DataRow(163, 32, 5000)]
        [DataRow(210, 42, 6500)]
        public void Calculate_LeftoverGoesToThirdAndMiddleStepsStayOnTheLadder(int entries, int places, int fund)
        {
            PayoutResult result = PayoutCalculator.Calculate(entries, places, fund);
            int halfOfSecond = result.Amounts[1] / 2;
            List<int> bottomUp = [.. result.Amounts.Reverse()];
            int[] ladder = [0, 1, 2, 3, 5, 10, 15, 20, 25, 30];

            Assert.AreEqual(fund, result.Total);
            Assert.IsTrue(result.Amounts[2] >= halfOfSecond && result.Amounts[2] <= result.Amounts[1]);
            for (int i = 1; i < bottomUp.Count - 3; i++)
            {
                int step = bottomUp[i] - bottomUp[i - 1];
                CollectionAssert.Contains(ladder, step, $"step into place {places - i}: {string.Join(", ", result.Amounts)}");
            }
        }

        [TestMethod]
        public void Calculate_LeftoverWithNoMiddlePlaces_GoesToThird()
        {
            PayoutResult result = PayoutCalculator.Calculate(20, 4, 1830);

            CollectionAssert.AreEqual(new List<int> { 1000, 500, 265, 65 }, result.Amounts.ToList());
            Assert.AreEqual(0, result.Unallocated);
        }

        [TestMethod]
        [DataRow(120, 24, 3500)]
        [DataRow(160, 32, 5000)]
        [DataRow(160, 32, 4300)]
        [DataRow(210, 42, 7000)]
        [DataRow(210, 42, 6500)]
        [DataRow(130, 26, 3500)]
        [DataRow(60, 12, 2600)]
        [DataRow(40, 8, 2200)]
        public void Calculate_GivesOutWholeFundAndNeverDecreasesUpTheStandings(int entries, int places, int fund)
        {
            PayoutResult result = PayoutCalculator.Calculate(entries, places, fund);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.AreEqual(places, result.Amounts.Count);
            Assert.AreEqual(0, result.Unallocated, string.Join(", ", result.Amounts));
            Assert.AreEqual(fund, result.Total);

            // Reading from last place up, each place pays the same or more,
            // and each step is at least as big as the step below it (from 4th place down)
            List<int> bottomUp = [.. result.Amounts.Reverse()];
            for (int i = 1; i < bottomUp.Count; i++)
            {
                Assert.IsTrue(bottomUp[i] >= bottomUp[i - 1], $"place {places - i} pays less than the place below it");
            }
            for (int i = 2; i < bottomUp.Count - 2; i++)
            {
                int step = bottomUp[i] - bottomUp[i - 1];
                int stepBelow = bottomUp[i - 1] - bottomUp[i - 2];
                Assert.IsTrue(step >= stepBelow,
                    $"step into place {places - i} (${step}) is smaller than the step below it (${stepBelow}): {string.Join(", ", result.Amounts)}");
            }
        }

        [TestMethod]
        public void Calculate_BottomPlacesClimbInSmallSteps()
        {
            PayoutResult result = PayoutCalculator.Calculate(160, 32, 5000);

            List<int> bottomUp = [.. result.Amounts.Reverse()];
            Assert.AreEqual(65, bottomUp[0]);
            Assert.AreEqual(67, bottomUp[1]);
            Assert.AreEqual(69, bottomUp[2]);
        }

        [TestMethod]
        public void Calculate_TightFundPaysEveryMiddlePlaceAtLeastTheEntryFee()
        {
            // 1000 + 500 + 250 + 65 for the fixed places, and 6 middle places at $65 = 2205
            PayoutResult result = PayoutCalculator.Calculate(50, 10, 2210);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.AreEqual(2210, result.Total);
            Assert.IsTrue(result.Amounts.Skip(3).All(a => a >= 65));
        }

        [TestMethod]
        public void Calculate_FundTooSmall_ReturnsError()
        {
            PayoutResult result = PayoutCalculator.Calculate(50, 10, 2000);

            Assert.IsFalse(result.Succeeded);
            StringAssert.Contains(result.Error, "$2,205");
            Assert.AreEqual(0, result.Amounts.Count);
        }

        [TestMethod]
        public void Calculate_FourthPlaceNeverPaysMoreThanThird()
        {
            // Far more money than 4 middle places can take without passing 3rd ($250)
            PayoutResult result = PayoutCalculator.Calculate(50, 8, 5000);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.IsTrue(result.Amounts[3] <= result.Amounts[2]);
            Assert.AreEqual(500, result.Amounts[2], "3rd takes the leftover only up to 2nd place's prize");
            Assert.IsTrue(result.Unallocated > 0);
            Assert.AreEqual(5000, result.Total + result.Unallocated);
        }

        [TestMethod]
        public void Calculate_FewerThanFourPlaces_PaysTopPlacesOnly()
        {
            PayoutResult result = PayoutCalculator.Calculate(20, 3, 1750);

            CollectionAssert.AreEqual(new List<int> { 1000, 500, 250 }, result.Amounts.ToList());
            Assert.AreEqual(0, result.Unallocated, string.Join(", ", result.Amounts));
        }

        [TestMethod]
        public void SplitTies_AveragesTiedPlacesAndKeepsTotal()
        {
            List<decimal> split = PayoutCalculator.SplitTies(
                [1000, 500, 250, 100, 90, 81, 65],
                [1, 2, 3, 4, 4, 4, 7]);

            CollectionAssert.AreEqual(new List<decimal> { 1000, 500, 250, 90.34m, 90.33m, 90.33m, 65 }, split);
            Assert.AreEqual(2086m, split.Sum());
        }
    }
}
