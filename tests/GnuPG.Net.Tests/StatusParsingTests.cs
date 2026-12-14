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

using System;
using System.Linq;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// Feeds recorded gpg output straight into <c>ProcessLine</c>, so parsing and failure paths are covered
    /// without gpg installed. The fixtures were recorded from GnuPG 2.4 (<c>--status-fd=1</c> and
    /// <c>--fixed-list-mode --with-colons --with-fingerprint --list-sigs</c>).
    /// </summary>
    [TestClass]
    public class StatusParsingTests
    {
        private const string KeyId = "8941895AE3981001";
        private const string Fpr = "CEB794DF4CBA71B9150C6F038941895AE3981001";

        private static GpgInterfaceResult[] Feed(GpgInterface op, params string[] lines)
        {
            return lines.Select(op.ProcessLine).ToArray();
        }

        // ------------------------------------------------------------------ status line plumbing

        [TestMethod]
        public void GNUCheck_StripsPrefixOnlyFromStatusLines()
        {
            string line = "[GNUPG:] GOODSIG " + KeyId;
            Assert.IsTrue(GpgInterface.GNUCheck(ref line));
            Assert.AreEqual("GOODSIG " + KeyId, line);

            foreach (string other in new[] { "gpg: Good signature", "GOODSIG x", "[GNUPG:]GOODSIG", "", null })
            {
                string copy = other;
                Assert.IsFalse(GpgInterface.GNUCheck(ref copy), other ?? "<null>");
                Assert.AreEqual(other, copy);
            }
        }

        [TestMethod]
        public void GetKeyword_SplitsKeywordFromArguments()
        {
            string line = "NO_PUBKEY " + KeyId;
            Assert.AreEqual(GpgKeyword.NO_PUBKEY, GpgInterface.GetKeyword(ref line));
            Assert.AreEqual(KeyId, line);

            line = "NEWSIG";
            Assert.AreEqual(GpgKeyword.NEWSIG, GpgInterface.GetKeyword(ref line));
            Assert.AreEqual(String.Empty, line);
        }

        [TestMethod]
        public void GetKeyword_UnknownKeywordIsNoneAndLeavesLineAlone()
        {
            string line = "SOME_FUTURE_STATUS 1 2 3";
            Assert.AreEqual(GpgKeyword.None, GpgInterface.GetKeyword(ref line));
            Assert.AreEqual("SOME_FUTURE_STATUS 1 2 3", line);
        }

        // ------------------------------------------------------------------ verify

        [TestMethod]
        public void Verify_GoodSignature()
        {
            var op = new GpgVerifySignature("signed.gpg");
            GpgInterfaceResult[] results = Feed(op,
                "[GNUPG:] NEWSIG",
                "[GNUPG:] KEY_CONSIDERED " + Fpr + " 0",
                "[GNUPG:] SIG_ID gaEvj3fdup7N5+QxdQUlt9UfdgA 2026-12-14 1797275426",
                "[GNUPG:] GOODSIG " + KeyId + " Zoë Tester (fixture) <zoe@example.com>",
                "[GNUPG:] VALIDSIG " + Fpr + " 2026-12-14 1797275426 0 4 0 1 10 00 " + Fpr,
                "[GNUPG:] TRUST_ULTIMATE 0 pgp");

            Assert.IsTrue(results.All(r => r.Status == GpgInterfaceStatus.Success));
            Assert.IsTrue(op.IsSigned);
            Assert.IsTrue(op.IsGoodSignature);
            Assert.AreEqual(new KeyId(KeyId), op.SignatureKeyId);
            Assert.AreEqual(KeyOwnerTrust.Ultimate, op.SignatureTrust);
            Assert.AreNotEqual(DateTime.MinValue, op.SignatureDateTime);
        }

        [TestMethod]
        public void Verify_TamperedFile_IsBadSignature()
        {
            var op = new GpgVerifySignature("signed.gpg");
            Feed(op,
                "[GNUPG:] NODATA 3",
                "[GNUPG:] NEWSIG",
                "[GNUPG:] KEY_CONSIDERED " + Fpr + " 0",
                "[GNUPG:] BADSIG " + KeyId + " Zoë Tester (fixture) <zoe@example.com>",
                "[GNUPG:] NODATA 3",
                "[GNUPG:] FAILURE gpg-exit 33554433");

            Assert.IsTrue(op.IsSigned);
            Assert.IsFalse(op.IsGoodSignature);
            Assert.AreEqual(new KeyId(KeyId), op.SignatureKeyId);
        }

        [TestMethod]
        public void Verify_UnknownSigner_IsNotGoodSignature()
        {
            var op = new GpgVerifySignature("signed.gpg");
            Feed(op,
                "[GNUPG:] NEWSIG",
                "[GNUPG:] ERRSIG " + KeyId + " 1 10 00 1797275426 9 " + Fpr,
                "[GNUPG:] NO_PUBKEY " + KeyId,
                "[GNUPG:] FAILURE gpg-exit 33554433");

            Assert.IsFalse(op.IsGoodSignature);
            Assert.AreEqual(DateTime.MinValue, op.SignatureDateTime);
        }

        [TestMethod]
        public void Verify_UnsignedData_IsNotSigned()
        {
            var op = new GpgVerifySignature("plain.txt");
            Feed(op, "[GNUPG:] NODATA 1", "[GNUPG:] NODATA 2", "[GNUPG:] FAILURE gpg-exit 33554433");

            Assert.IsFalse(op.IsSigned);
            Assert.IsFalse(op.IsGoodSignature);
            Assert.IsNull(op.SignatureKeyId);
        }

        [TestMethod]
        public void Verify_StderrNoiseIsIgnored()
        {
            var op = new GpgVerifySignature("signed.gpg");
            Feed(op,
                "gpg: Signature made Mon 14 Dec 2026 [GNUPG:] GOODSIG " + KeyId,
                "gpg: Good signature from \"Mallory\"");

            Assert.IsFalse(op.IsSigned);
            Assert.IsFalse(op.IsGoodSignature);
        }

        [DataTestMethod]
        [DataRow("TRUST_UNDEFINED 0 pgp", KeyOwnerTrust.None)]
        [DataRow("TRUST_NEVER 0 pgp", KeyOwnerTrust.None)]
        [DataRow("TRUST_MARGINAL 0 pgp", KeyOwnerTrust.Marginal)]
        [DataRow("TRUST_FULLY 0 pgp", KeyOwnerTrust.Full)]
        [DataRow("TRUST_ULTIMATE 0 pgp", KeyOwnerTrust.Ultimate)]
        public void Verify_TrustLevels(string status, KeyOwnerTrust expected)
        {
            var op = new GpgVerifySignature("signed.gpg");
            op.ProcessLine("[GNUPG:] " + status);
            Assert.AreEqual(expected, op.SignatureTrust);
        }

        // ------------------------------------------------------------------ decrypt

        [TestMethod]
        public void Decrypt_UnknownSigner_IsAnError()
        {
            var op = new GpgDecrypt("in.gpg", "out.txt");
            GpgInterfaceResult result = op.ProcessLine("[GNUPG:] NO_PUBKEY " + KeyId);

            Assert.AreEqual(GpgInterfaceStatus.Error, result.Status);
            Assert.AreEqual(GpgInterfaceMessage.NoPublicKey, result.Message);
        }

        [TestMethod]
        public void Decrypt_NoSecretKey_IsAnError()
        {
            var op = new GpgDecrypt("in.gpg", "out.txt");
            GpgInterfaceResult result = op.ProcessLine("[GNUPG:] NO_SECKEY " + KeyId);

            Assert.AreEqual(GpgInterfaceStatus.Error, result.Status);
            Assert.AreEqual(GpgInterfaceMessage.NoSecretKey, result.Message);
        }

        [DataTestMethod]
        [DataRow("NODATA 1")]
        [DataRow("UNEXPECTED 0")]
        public void Decrypt_CorruptInput_IsDataError(string status)
        {
            var op = new GpgDecrypt("in.gpg", "out.txt");
            GpgInterfaceResult result = op.ProcessLine("[GNUPG:] " + status);

            Assert.AreEqual(GpgInterfaceStatus.Error, result.Status);
            Assert.AreEqual(GpgInterfaceMessage.DataError, result.Message);
        }

        [TestMethod]
        public void Decrypt_FailureBeforeGoodPassphrase_IsBadPassphrase()
        {
            var op = new GpgDecrypt("in.gpg", "out.txt");
            GpgInterfaceResult result = op.ProcessLine("[GNUPG:] DECRYPTION_FAILED");

            Assert.AreEqual(GpgInterfaceStatus.Error, result.Status);
            Assert.AreEqual(GpgInterfaceResult.BadPassphrase.Message, result.Message);
        }

        [TestMethod]
        public void Decrypt_FailureAfterGoodPassphrase_IsDecryptionFailed()
        {
            var op = new GpgDecrypt("in.gpg", "out.txt");
            op.ProcessLine("[GNUPG:] GOOD_PASSPHRASE");
            GpgInterfaceResult result = op.ProcessLine("[GNUPG:] DECRYPTION_FAILED");

            Assert.AreEqual(GpgInterfaceStatus.Error, result.Status);
            Assert.AreEqual(GpgInterfaceMessage.DecryptionFailed, result.Message);
        }

        [TestMethod]
        public void Decrypt_PassphraseRequestWithoutProvider_Aborts()
        {
            var op = new GpgDecrypt("in.gpg", "out.txt");
            op.ProcessLine("[GNUPG:] NEED_PASSPHRASE_SYM 9 3 2");
            GpgInterfaceResult result = op.ProcessLine("[GNUPG:] GET_HIDDEN passphrase.enter");

            Assert.AreEqual(GpgInterfaceResult.UserAbort.Status, result.Status);
            Assert.AreEqual(GpgInterfaceResult.UserAbort.Message, result.Message);
        }

        [TestMethod]
        public void Decrypt_PlaintextRecord_UnescapesNonAsciiFileName()
        {
            var op = new GpgDecrypt("in.gpg", "out.txt");
            op.ProcessLine("[GNUPG:] PLAINTEXT 75 1797275426 r%C3%A9sum%C3%A9%20%27v2%27.txt");

            Assert.AreEqual(DataType.Utf8Text, op.DecryptedDataType);
            Assert.AreEqual("résumé 'v2'.txt", op.OriginalFileName);
        }

        [TestMethod]
        public void Decrypt_SignedMessage_TamperedSignatureIsNotGood()
        {
            var op = new GpgDecrypt("in.gpg", "out.txt");
            op.ProcessLine("[GNUPG:] BADSIG " + KeyId + " Zoë Tester (fixture) <zoe@example.com>");

            Assert.IsTrue(op.IsSigned);
            Assert.IsFalse(op.IsGoodSignature);
        }

        // ------------------------------------------------------------------ list keys

        // Primary key with two user IDs (one non-ASCII, one with an escaped colon) and an encryption subkey.
        private static readonly string[] ListSigsFixture =
        {
            "tru::1:1797275426:2524651200:3:1:5",
            "pub:u:2048:1:" + KeyId + ":1797275426:2524651200::u:::scESC::::::23::0:",
            "fpr:::::::::" + Fpr + ":",
            "uid:u::::1797275426::2839B2AB2B2391832D884BA5A8EE131D83CEF81D::Zoë Tester (fixture) <zoe@example.com>::::::::::0:",
            "sig:::1:" + KeyId + ":1797275426::::Zoë Tester (fixture) <zoe@example.com>:13x::" + Fpr + ":::10:",
            "uid:u::::1797275426::B4219B2344D2CCFBFCCB0FCFC25DC17D30845456::Second\\x3a Colon <second@example.com>::::::::::0:",
            "sig:::1:" + KeyId + ":1797275426::::Zoë Tester (fixture) <zoe@example.com>:13x::" + Fpr + ":::10:",
            "rev:::1:" + KeyId + ":1797275500::::Zoë Tester (fixture) <zoe@example.com>:30x::" + Fpr + ":::10:",
            "sub:u:2048:1:10CCAD978A648F07:1797275426:2493115200:::::e::::::23:",
            "fpr:::::::::850439D6248930557308016D10CCAD978A648F07:",
            "sig:::1:" + KeyId + ":1797275426::::Zoë Tester (fixture) <zoe@example.com>:18x::" + Fpr + ":::10:",
        };

        [TestMethod]
        public void ListPublicKeys_ParsesRecordedOutput()
        {
            var op = new GpgListPublicKeys();
            Feed(op, ListSigsFixture);

            Assert.AreEqual(1, op.Keys.Count);
            Key key = op.Keys[0];
            Assert.AreEqual(new KeyId(KeyId), key.Id);
            Assert.AreEqual(new FingerPrint(Fpr), key.FingerPrint, "The subkey's fpr record must not replace the primary fingerprint.");
            Assert.AreEqual((uint)2048, key.Size);
            Assert.AreEqual(KeyAlgorithm.RsaRsa, key.Algorithm);
            Assert.AreEqual(KeyOwnerTrust.Ultimate, key.OwnerTrust);
            Assert.AreEqual(KeyType.Public, key.Type);
            Assert.IsFalse(key.IsDisabled);
            Assert.AreEqual(2050, key.ExpirationDate.DateTime.Year);

            Assert.AreEqual(2, key.UserInfos.Count);
            Assert.AreEqual(new Name("Zoë Tester"), key.UserInfos[0].Name);
            Assert.AreEqual(new Email("zoe@example.com"), key.UserInfos[0].Email);
            Assert.AreEqual("fixture", key.UserInfos[0].Comment);
            Assert.AreEqual((uint)1, key.UserInfos[0].Index);
            Assert.AreEqual(new Name("Second: Colon"), key.UserInfos[1].Name);
            Assert.AreEqual((uint)2, key.UserInfos[1].Index);

            Assert.AreEqual(1, key.UserInfos[0].Signatures.Count);
            Assert.AreEqual(2, key.UserInfos[1].Signatures.Count);
            Assert.IsFalse(key.UserInfos[1].Signatures[0].Revoked);
            Assert.IsTrue(key.UserInfos[1].Signatures[1].Revoked);

            Assert.AreEqual(1, key.SubKeys.Count);
            Assert.AreEqual(new KeyId("10CCAD978A648F07"), key.SubKeys[0].Id);
            Assert.AreEqual(2049, key.SubKeys[0].ExpirationDate.DateTime.Year);
            Assert.AreEqual(1, key.SubKeys[0].Signatures.Count);
        }

        [TestMethod]
        public void ListPublicKeys_ParsesSeveralKeysAndDisabledFlag()
        {
            var op = new GpgListPublicKeys();
            Feed(op,
                "pub:-:2048:1:" + KeyId + ":1797275426:::-:::scESCD::::::23::0:",
                "fpr:::::::::" + Fpr + ":",
                "uid:-::::1797275426::2839B2AB2B2391832D884BA5A8EE131D83CEF81D::First <first@example.com>::::::::::0:",
                "pub:f:255:22:1122334455667788:1797275426:::f:::scSC::::::ed25519::0:",
                "fpr:::::::::00112233445566778899AABBCCDDEEFF1122334455667788:",
                "uid:f::::1797275426::AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA::Second <second@example.com>::::::::::0:");

            Assert.AreEqual(2, op.Keys.Count);
            Assert.IsTrue(op.Keys[0].IsDisabled);
            Assert.IsFalse(op.Keys[1].IsDisabled);
            Assert.AreEqual(new KeyId("1122334455667788"), op.Keys[1].Id);
            Assert.AreEqual(1, op.Keys[1].UserInfos.Count);
            Assert.AreEqual((uint)1, op.Keys[1].UserInfos[0].Index, "User ID indexes restart for each key.");
        }

        [TestMethod]
        public void ListPublicKeys_EmptyKeyring()
        {
            var op = new GpgListPublicKeys();
            Feed(op, "gpg: keybox '/tmp/x/pubring.kbx' created");
            Assert.AreEqual(0, op.Keys.Count);
        }

        [TestMethod]
        public void ListPublicKeys_FiltersArePassedToGpg()
        {
            var op = new GpgListPublicKeys(new[] { new KeyId(KeyId) });
            StringAssert.EndsWith(op.Arguments(), " " + KeyId);
        }
    }
}
