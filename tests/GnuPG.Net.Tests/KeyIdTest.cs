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
    public class KeyIdTest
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
            Assert.IsFalse(KeyId.IsValid(null));
            Assert.IsFalse(KeyId.IsValid(String.Empty));
            Assert.IsFalse(KeyId.IsValid("unit test"));
            Assert.IsFalse(KeyId.IsValid("子子子子子子子子子子子子子子子子"));
            Assert.IsTrue(KeyId.IsValid("0123456789ABCDEF"));
        }

        [TestMethod]
        public void IsValidAcceptsFingerprints()
        {
            Assert.IsTrue(KeyId.IsValid("0123456789abcdef0123456789ABCDEF01234567"));
            Assert.IsTrue(KeyId.IsValid("0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF"));
        }

        [TestMethod]
        public void IsValidRejectsNonHexAndOtherLengths()
        {
            Assert.IsFalse(KeyId.IsValid("0123456789ABCDEG"));
            Assert.IsFalse(KeyId.IsValid("ZZZZZZZZZZZZZZZZ"));
            Assert.IsFalse(KeyId.IsValid("89ABCDEF"));
            Assert.IsFalse(KeyId.IsValid("0123456789ABCDEF0"));
            Assert.IsFalse(KeyId.IsValid("0123456789ABCDEF0123456789ABCDEF0123456"));
            Assert.IsFalse(KeyId.IsValid("0123 4567 89AB CDEF 0123 4567 89AB CDEF 0123 4567"));
            Assert.IsFalse(KeyId.IsValid("0x0123456789ABCDEF"));
            Assert.IsFalse(KeyId.IsValid("0123456789ABCDE\n"));
        }

        [TestMethod]
        public void FingerprintIsNormalisedToUpperCase()
        {
            KeyId keyId = new KeyId("0123456789abcdef0123456789abcdef01234567");
            Assert.AreEqual("0123456789ABCDEF0123456789ABCDEF01234567", keyId.ToString());
            Assert.IsTrue(keyId.IsFingerPrint);
            Assert.IsFalse(new KeyId("0123456789ABCDEF").IsFingerPrint);
        }

        [TestMethod]
        public void KeyIdFromFingerPrint()
        {
            KeyId keyId = new KeyId(new FingerPrint("0123456789ABCDEF0123456789ABCDEF01234567"));
            Assert.AreEqual(new KeyId("0123456789ABCDEF0123456789ABCDEF01234567"), keyId);
            Assert.IsTrue(keyId.IsFingerPrint);
        }

        [TestMethod]
        [ExpectedException(typeof(InvalidKeyIdException))]
        public void KeyIdFromNullFingerPrint()
        {
            new KeyId((FingerPrint)null);
        }

        [TestMethod]
        [ExpectedException(typeof(InvalidKeyIdException))]
        public void KeyIdFromFingerPrintRejectsLongKeyId()
        {
            new KeyId(new FingerPrint("0123456789ABCDEF"));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        [ExpectedException(typeof(InvalidKeyIdException))]
        public void KeyIdConstructorTest1()
        {
            new KeyId((String)null);
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        [ExpectedException(typeof(InvalidKeyIdException))]
        public void KeyIdConstructorTest2()
        {
            new KeyId(String.Empty);
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        [ExpectedException(typeof(InvalidKeyIdException))]
        public void KeyIdConstructorTest3()
        {
            new KeyId("i am a test");
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void KeyIdConstructorTest4()
        {
            new KeyId("0123456789ABCDEF");
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void EqualsTest()
        {
            Assert.IsFalse(new KeyId("0123456789ABCDEF").Equals(null));
            Assert.IsFalse(new KeyId("A123456789ABCDEF").Equals(new KeyId("B123456789ABCDEF")));
            Assert.IsTrue(new KeyId("0123456789ABCDEF").Equals(new KeyId("0123456789ABCDEF")));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void StaticEqualsTest()
        {
            Assert.IsTrue(KeyId.Equals(null, null));
            Assert.IsFalse(KeyId.Equals(new KeyId("0123456789ABCDEF"), null));
            Assert.IsFalse(KeyId.Equals(null, new KeyId("0123456789ABCDEF")));
            Assert.IsFalse(KeyId.Equals(new KeyId("A123456789ABCDEF"), new KeyId("B123456789ABCDEF")));
            Assert.IsTrue(KeyId.Equals(new KeyId("0123456789ABCDEF"), new KeyId("0123456789ABCDEF")));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void ToStringTest()
        {
            Assert.AreEqual("0123456789ABCDEF", new KeyId("0123456789ABCDEF").ToString());
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void op_EqualityTest()
        {
            Assert.IsTrue(((KeyId)null) == ((KeyId)null));
            Assert.IsFalse((new KeyId("0123456789ABCDEF")) == ((KeyId)null));
            Assert.IsFalse(((KeyId)null) == (new KeyId("0123456789ABCDEF")));
            Assert.IsFalse((new KeyId("A123456789ABCDEF")) == (new KeyId("B123456789ABCDEF")));
            Assert.IsTrue((new KeyId("0123456789ABCDEF")) == (new KeyId("0123456789ABCDEF")));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void op_InequalityTest()
        {
            Assert.IsFalse(((KeyId)null) != ((KeyId)null));
            Assert.IsTrue((new KeyId("0123456789ABCDEF")) != ((KeyId)null));
            Assert.IsTrue(((KeyId)null) != (new KeyId("0123456789ABCDEF")));
            Assert.IsTrue((new KeyId("A123456789ABCDEF")) != (new KeyId("B123456789ABCDEF")));
            Assert.IsFalse((new KeyId("0123456789ABCDEF")) != (new KeyId("0123456789ABCDEF")));
        }

        [TestMethod]
        [Owner("Jimmy Gilles (jimmygilles@gmail.com)")]
        public void op_ImplicitTest()
        {
            Assert.AreEqual("0123456789ABCDEF", new KeyId("0123456789ABCDEF"));
        }
    }
}
