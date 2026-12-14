#region License
/*
    Copyright (c) 2026 GnuPG.Net contributors.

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

using System.Collections.Generic;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    [TestClass]
    public class KeyListingParserTests
    {
        private static IList<Key> Parse(KeyType type, params string[] lines)
        {
            var keys = new List<Key>();
            var parser = new KeyListingParser(keys, type);
            foreach (string line in lines)
                parser.ProcessLine(line);
            return keys;
        }

        [TestMethod]
        public void PublicListing_BuildsKeyWithSubkeyUserIdAndSignatures()
        {
            IList<Key> keys = Parse(KeyType.Public,
                "tru::1:1700000000:0:3:1:5",
                "pub:u:255:22:1111222233334444:1700000000:::u:::scESCD::::::23::0:",
                "fpr:::::::::AAAABBBBCCCCDDDDEEEEFFFF1111222233334444:",
                "uid:u::::1700000000::HASH::Alice <alice@example.com>::::::::::0:",
                "sig:::22:1111222233334444:1700000000::::Alice <alice@example.com>:13x::AAAABBBBCCCCDDDDEEEEFFFF1111222233334444:::8:",
                "sub:u:255:18:5555666677778888:1700000000::::::e::::::23:",
                "fpr:::::::::0000000000000000000000005555666677778888:",
                "rev:::22:1111222233334444:1700000001::::Alice <alice@example.com>:28x:::::8:");

            Assert.AreEqual(1, keys.Count);
            Key key = keys[0];
            Assert.AreEqual(KeyType.Public, key.Type);
            Assert.AreEqual(new KeyId("1111222233334444"), key.Id);
            Assert.AreEqual("AAAABBBBCCCCDDDDEEEEFFFF1111222233334444", key.FingerPrint.ToString());
            Assert.AreEqual(255u, key.Size);
            Assert.AreEqual(KeyOwnerTrust.Ultimate, key.OwnerTrust);
            Assert.IsTrue(key.IsDisabled);

            Assert.AreEqual(1, key.UserInfos.Count);
            Assert.AreEqual(1u, key.UserInfos[0].Index);
            Assert.AreEqual(1, key.UserInfos[0].Signatures.Count);
            Assert.IsFalse(key.UserInfos[0].Signatures[0].Revoked);

            Assert.AreEqual(1, key.SubKeys.Count);
            Assert.AreEqual(new KeyId("5555666677778888"), key.SubKeys[0].Id);
            Assert.IsFalse(key.SubKeys[0].IsDisabled);
            Assert.AreEqual(1, key.SubKeys[0].Signatures.Count);
            Assert.IsTrue(key.SubKeys[0].Signatures[0].Revoked);
        }

        [TestMethod]
        public void SecretListing_UsesSameParserForSecAndSsb()
        {
            IList<Key> keys = Parse(KeyType.Secret,
                "sec:u:255:22:1111222233334444:1700000000:::u:::scESC:::+:::23::0:",
                "fpr:::::::::AAAABBBBCCCCDDDDEEEEFFFF1111222233334444:",
                "uid:u::::1700000000::HASH::Alice <alice@example.com>::::::::::0:",
                "ssb:u:255:18:5555666677778888:1700000000:::::e:::+:::23:",
                "fpr:::::::::0000000000000000000000005555666677778888:",
                "sec:-:3072:1:9999AAAA9999AAAA:1700000000::::::scESC:::+:::23::0:",
                "uid:-::::1700000000::HASH::Bob <bob@example.com>::::::::::0:");

            Assert.AreEqual(2, keys.Count);
            Assert.AreEqual(KeyType.Secret, keys[0].Type);
            Assert.AreEqual("AAAABBBBCCCCDDDDEEEEFFFF1111222233334444", keys[0].FingerPrint.ToString());
            Assert.AreEqual(1, keys[0].SubKeys.Count);
            Assert.AreEqual(1, keys[0].UserInfos.Count);

            Assert.AreEqual(new KeyId("9999AAAA9999AAAA"), keys[1].Id);
            Assert.IsNull(keys[1].FingerPrint);
            Assert.AreEqual(1, keys[1].UserInfos.Count);
            Assert.AreEqual(1u, keys[1].UserInfos[0].Index);
        }

        [TestMethod]
        public void RecordsBeforeAnyPrimaryKey_AreIgnored()
        {
            IList<Key> keys = Parse(KeyType.Public,
                "uid:u::::1700000000::HASH::Orphan <o@example.com>::::::::::0:",
                "sub:u:255:18:5555666677778888:1700000000::::::e::::::23:",
                "uat:u::::1700000000::HASH::1 2000::::::::::0:",
                "sig:::22:1111222233334444:1700000000::::x:13x:::::8:",
                "fpr:::::::::AAAABBBBCCCCDDDDEEEEFFFF1111222233334444:");

            Assert.AreEqual(0, keys.Count);
        }
    }
}
