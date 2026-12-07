using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Deployment;
using System;
using System.IO;

namespace NineTapTourTests.Deployment
{
    [TestClass]
    public class DeploymentTests
    {
        [TestMethod]
        [DataRow(@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=NineTapDb2025;Integrated Security=True", true)]
        [DataRow(@"Server=(LocalDB)\MSSQLLocalDB;Database=NineTapDb2025;Trusted_Connection=True", true)]
        [DataRow(@"Data Source=.\SQLEXPRESS;Initial Catalog=NineTapDb2025;Integrated Security=True", false)]
        [DataRow(@"Server=tcp:example.database.windows.net;Database=NineTapDb2025", false)]
        [DataRow("", false)]
        [DataRow(null, false)]
        public void UsesLocalDb_DetectsLocalDbDataSources(string connectionString, bool expected)
        {
            Assert.AreEqual(expected, LocalDbCheck.UsesLocalDb(connectionString));
        }

        /// <summary>
        /// The apps' shortcuts are named after the titles, so the packaging script has to use the same
        /// names as DeployedApp.
        /// </summary>
        [TestMethod]
        [DataRow("Tour")]
        [DataRow("MemberImport")]
        public void PackageScript_MatchesDeployedApp(string appName)
        {
            DeployedApp app = appName == "Tour" ? DeployedApp.Tour : DeployedApp.MemberImport;
            string script = File.ReadAllText(FindRepositoryFile(Path.Combine("packaging", "package.sh")));

            StringAssert.Contains(script, $" {app.PackId} \"{app.ProductName}\"");
        }

        private static string FindRepositoryFile(string relativePath)
        {
            for (DirectoryInfo folder = new(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string path = Path.Combine(folder.FullName, relativePath);
                if (File.Exists(path))
                {
                    return path;
                }
            }
            throw new FileNotFoundException($"Couldn't find {relativePath} above {AppContext.BaseDirectory}.");
        }
    }
}
