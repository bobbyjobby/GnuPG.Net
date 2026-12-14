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
using System.IO;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// Feeds gpg status lines straight into the parsers, so no gpg binary is needed.
    /// </summary>
    [TestClass]
    public class StatusLineParsingTests
    {
        private static GpgDecrypt NewDecrypt()
        {
            return new GpgDecrypt("in.gpg", "out.txt");
        }

        [TestMethod]
        public void Decrypt_PlaintextLengthOver2GiB_IsReadAsInt64()
        {
            GpgDecrypt decrypt = NewDecrypt();

            GpgInterfaceResult result = decrypt.ProcessLineSafely("[GNUPG:] PLAINTEXT_LENGTH 5000000000");

            Assert.AreEqual(GpgInterfaceStatus.Success, result.Status);
            Assert.AreEqual(5000000000L, decrypt.DecryptedDataLength);
        }

        [TestMethod]
        public void Decrypt_PlaintextLengthAtInt64Max_IsRead()
        {
            GpgDecrypt decrypt = NewDecrypt();

            decrypt.ProcessLine("[GNUPG:] PLAINTEXT_LENGTH 9223372036854775807");

            Assert.AreEqual(Int64.MaxValue, decrypt.DecryptedDataLength);
        }

        [DataTestMethod]
        [DataRow("[GNUPG:] PLAINTEXT_LENGTH 99999999999999999999")]
        [DataRow("[GNUPG:] PLAINTEXT_LENGTH -1")]
        [DataRow("[GNUPG:] PLAINTEXT_LENGTH abc")]
        [DataRow("[GNUPG:] PLAINTEXT_LENGTH")]
        public void Decrypt_BadPlaintextLength_IsIgnored(String line)
        {
            GpgDecrypt decrypt = NewDecrypt();

            GpgInterfaceResult result = decrypt.ProcessLine(line);

            Assert.AreEqual(GpgInterfaceStatus.Success, result.Status);
            Assert.AreEqual(0L, decrypt.DecryptedDataLength);
        }

        [TestMethod]
        public void Decrypt_Plaintext_ParsesTypeDateAndFileName()
        {
            GpgDecrypt decrypt = NewDecrypt();

            decrypt.ProcessLine("[GNUPG:] PLAINTEXT 62 1700000000 my%20file.txt");

            Assert.AreEqual(DataType.Binary, decrypt.DecryptedDataType);
            Assert.AreEqual(Utils.ConvertTimestamp(1700000000), decrypt.EncryptionDateTime);
            Assert.AreEqual("my file.txt", decrypt.OriginalFileName);
        }

        [DataTestMethod]
        [DataRow("[GNUPG:] PLAINTEXT 62")]
        [DataRow("[GNUPG:] PLAINTEXT 62 notanumber")]
        [DataRow("[GNUPG:] PLAINTEXT")]
        public void Decrypt_TruncatedOrBadPlaintext_DoesNotThrow(String line)
        {
            GpgDecrypt decrypt = NewDecrypt();

            GpgInterfaceResult result = decrypt.ProcessLine(line);

            Assert.AreEqual(GpgInterfaceStatus.Success, result.Status);
            Assert.AreEqual(DateTime.MinValue, decrypt.EncryptionDateTime);
            Assert.IsNull(decrypt.OriginalFileName);
        }

        [DataTestMethod]
        [DataRow("[GNUPG:] VALIDSIG ABCDEF")]
        [DataRow("[GNUPG:] VALIDSIG ABCDEF 2026-12-14 garbage")]
        [DataRow("[GNUPG:] VALIDSIG ABCDEF 2026-12-14 2026-99-99T99:99:99")]
        public void Decrypt_BadValidSig_DoesNotThrow(String line)
        {
            GpgDecrypt decrypt = NewDecrypt();

            GpgInterfaceResult result = decrypt.ProcessLine(line);

            Assert.AreEqual(GpgInterfaceStatus.Success, result.Status);
            Assert.AreEqual(DateTime.MinValue, decrypt.SignatureDateTime);
        }

        [TestMethod]
        public void Decrypt_NeedPassphraseWithoutKeyId_DoesNotThrow()
        {
            Assert.AreEqual(GpgInterfaceStatus.Success, NewDecrypt().ProcessLine("[GNUPG:] NEED_PASSPHRASE").Status);
        }

        [TestMethod]
        public void ProcessLineSafely_SkipsAndLogsUnparsableLineInAnyOperation()
        {
            // GpgSign still uses Int32.Parse on SIG_CREATED; the base class must keep that
            // from aborting the run.
            GpgSign sign = new GpgSign(new KeyId("0123456789ABCDEF"), "in.txt", "out.sig", false);
            StringWriter log = new StringWriter();
            sign.LogWriter = log;

            GpgInterfaceResult result = sign.ProcessLineSafely("[GNUPG:] SIG_CREATED D notanumber 8 00 1700000000 FPR");

            Assert.AreEqual(GpgInterfaceStatus.Success, result.Status);
            StringAssert.Contains(log.ToString(), "FormatException");
        }
    }
}
