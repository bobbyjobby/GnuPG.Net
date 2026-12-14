#region License
/*
    Copyright (c) 2011 Jimmy Gilles <jimmygilles@gmail.com>
    Modified by GnuPG.Net contributors, 2026: renamed the namespace.

    This file is part of GnuPG.Net, a fork of GpgApi.

    GnuPG.Net is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, version 3 of the License.

    GnuPG.Net is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with GnuPG.Net. If not, see <http://www.gnu.org/licenses/>.
*/
#endregion License

using System;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    [TestClass]
    public class EmailTest
    {
        private TestContext testContextInstance;

        public TestContext TestContext
        {
            get { return testContextInstance; }
            set { testContextInstance = value; }
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void IsValidTest()
        {
            Assert.IsFalse(Email.IsValid(null));
            Assert.IsFalse(Email.IsValid(String.Empty));
            Assert.IsFalse(Email.IsValid("unit test"));
            Assert.IsTrue(Email.IsValid("unittest@unittest.com"));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        [ExpectedException(typeof(InvalidEmailAddressException))]
        public void EmailConstructorTest1()
        {
            new Email(null);
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        [ExpectedException(typeof(InvalidEmailAddressException))]
        public void EmailConstructorTest2()
        {
            new Email(String.Empty);
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        [ExpectedException(typeof(InvalidEmailAddressException))]
        public void EmailConstructorTest3()
        {
            new Email("i am a test");
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void EmailConstructorTest4()
        {
            new Email("unittest@unittest.com");
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void EqualsTest()
        {
            Assert.IsFalse(new Email("unittest@unittest.com").Equals(null));
            Assert.IsFalse(new Email("unittest1@unittest.com").Equals(new Email("unittest2@unittest.com")));
            Assert.IsTrue(new Email("unittest@unittest.com").Equals(new Email("unittest@unittest.com")));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void StaticEqualsTest()
        {
            Assert.IsTrue(Email.Equals(null, null));
            Assert.IsFalse(Email.Equals(new Email("unittest@unittest.com"), null));
            Assert.IsFalse(Email.Equals(null, new Email("unittest@unittest.com")));
            Assert.IsFalse(Email.Equals(new Email("unittest1@unittest.com"), new Email("unittest2@unittest.com")));
            Assert.IsTrue(Email.Equals(new Email("unittest@unittest.com"), new Email("unittest@unittest.com")));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void ToStringTest()
        {
            Assert.AreEqual("unittest@unittest.com", new Email("unittest@unittest.com").ToString());
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void op_EqualityTest()
        {
            Assert.IsTrue(((Email)null) == ((Email)null));
            Assert.IsFalse((new Email("unittest@unittest.com")) == ((Email)null));
            Assert.IsFalse(((Email)null) == (new Email("unittest@unittest.com")));
            Assert.IsFalse((new Email("unittest1@unittest.com")) == (new Email("unittest2@unittest.com")));
            Assert.IsTrue((new Email("unittest@unittest.com")) == (new Email("unittest@unittest.com")));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void op_InequalityTest()
        {
            Assert.IsFalse(((Email)null) != ((Email)null));
            Assert.IsTrue((new Email("unittest@unittest.com")) != ((Email)null));
            Assert.IsTrue(((Email)null) != (new Email("unittest@unittest.com")));
            Assert.IsTrue((new Email("unittest1@unittest.com")) != (new Email("unittest2@unittest.com")));
            Assert.IsFalse((new Email("unittest@unittest.com")) != (new Email("unittest@unittest.com")));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void op_ImplicitTest()
        {
            Assert.AreEqual("unittest@unittest.com", new Email("unittest@unittest.com"));
        }

        [DataTestMethod]
        [DataRow("a+b@x.com")]
        [DataRow("first.last@example.email")]
        [DataRow("someone@example.technology")]
        [DataRow("user@b\u00fccher.example")]
        [DataRow("\u7528\u6237@\u4f8b\u5b50.\u5e7f\u544a")]
        [DataRow("o'brien@example.co.uk")]
        [DataRow("user@localhost")]
        public void IsValidAcceptsRealWorldAddresses(String email)
        {
            Assert.IsTrue(Email.IsValid(email), email);
        }

        [DataTestMethod]
        [DataRow("@example.com")]
        [DataRow("user@")]
        [DataRow("@")]
        [DataRow("a@b@example.com")]
        [DataRow("user name@example.com")]
        [DataRow("user@example.com\nNAME")]
        [DataRow("user@example.com\r")]
        [DataRow("<user@example.com>")]
        [DataRow("user@exa>mple.com")]
        public void IsValidRejectsMalformedAddresses(String email)
        {
            Assert.IsFalse(Email.IsValid(email), email);
        }

        [TestMethod]
        public void SplitUserInfoKeepsPlusAddressAndLongTldInEmail()
        {
            Utils.SplitUserInfo("Alice Example (work) <alice+gpg@example.technology>", out Name name, out Email email, out String comment);

            Assert.AreEqual(new Name("Alice Example"), name);
            Assert.AreEqual(new Email("alice+gpg@example.technology"), email);
            Assert.AreEqual("work", comment);
        }

        [TestMethod]
        public void SplitUserInfoKeepsInternationalisedDomainInEmail()
        {
            Utils.SplitUserInfo("Bob <bob@b\u00fccher.example>", out Name name, out Email email, out String comment);

            Assert.AreEqual(new Name("Bob"), name);
            Assert.AreEqual(new Email("bob@b\u00fccher.example"), email);
            Assert.IsNull(comment);
        }
    }
}
