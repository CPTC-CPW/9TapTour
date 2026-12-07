using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Core.Data;
using NineTapTour.Core.Repositories;
using System.Linq;

namespace NineTapTour.IntegrationTests
{
    [TestClass]
    public class MemberRepositoryTests
    {
        [TestMethod]
        public void GetFirstMemberNumber_IsTheFirstNumberInTheMemberList()
        {
            MemberRepository repository = new(TestDatabase.DbFactory);

            int? firstMemberNumber = repository.GetFirstMemberNumber();

            // The Member Info form's First and Previous buttons used GetMemberList()[0]
            Assert.IsNotNull(firstMemberNumber);
            Assert.AreEqual(repository.GetMemberList()[0].Number, firstMemberNumber);
            using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
            Assert.AreEqual(db.Members.Min(m => m.Number), firstMemberNumber);
        }
    }
}
