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

using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// Feeds gpg status lines to <see cref="GpgImportKey"/> without running gpg.
    /// </summary>
    [TestClass]
    public class GpgImportKeyTest
    {
        private const string Fpr1 = "0123456789ABCDEF0123456789ABCDEF01234567";
        private const string Fpr2 = "89ABCDEF0123456789ABCDEF0123456789ABCDEF";

        private static GpgImportKey Feed(params string[] lines)
        {
            var op = new GpgImportKey("keys.asc");
            foreach (string line in lines)
                Assert.AreEqual(GpgInterfaceStatus.Success, op.ProcessLine(line).Status);
            return op;
        }

        [TestMethod]
        public void SeveralKeys_AreAllReported()
        {
            GpgImportKey op = Feed(
                "[GNUPG:] IMPORT_OK 1 " + Fpr1,
                "[GNUPG:] IMPORT_OK 0 " + Fpr2,
                "[GNUPG:] IMPORT_RES 2 0 1 0 1 0 0 0 0 0 0 0 0 0 0");

            Assert.AreEqual(2, op.ImportedKeys.Count);
            Assert.AreEqual(new FingerPrint(Fpr1), op.ImportedKeys[0].FingerPrint);
            Assert.AreEqual(Import.NewKey, op.ImportedKeys[0].Import);
            Assert.AreEqual(new FingerPrint(Fpr2), op.ImportedKeys[1].FingerPrint);
            Assert.AreEqual(Import.Unchanged, op.ImportedKeys[1].Import);

            // The legacy properties describe the last key only, and no longer mix in earlier keys' flags.
            Assert.AreEqual(new FingerPrint(Fpr2), op.FingerPrint);
            Assert.AreEqual(Import.Unchanged, op.Import);

            Assert.IsNotNull(op.Result);
            Assert.AreEqual(2, op.Result.Count);
            Assert.AreEqual(1, op.Result.Imported);
            Assert.AreEqual(1, op.Result.Unchanged);
        }

        [TestMethod]
        public void SecretKey_ReportedTwice_IsMergedIntoOneEntry()
        {
            // gpg reports the public part, then the secret part, of the same key.
            GpgImportKey op = Feed(
                "[GNUPG:] IMPORT_OK 1 " + Fpr1,
                "[GNUPG:] IMPORT_OK 17 " + Fpr1,
                "[GNUPG:] IMPORT_RES 1 0 1 0 0 0 0 0 0 1 1 0 0 0 0");

            Assert.AreEqual(1, op.ImportedKeys.Count);
            Assert.AreEqual(Import.NewKey | Import.ContainsPrivateKey, op.ImportedKeys[0].Import);
            Assert.AreEqual(1, op.Result.SecretKeysRead);
            Assert.AreEqual(1, op.Result.SecretKeysImported);
        }

        [TestMethod]
        public void UnchangedThenChanged_DropsUnchanged()
        {
            GpgImportKey op = Feed(
                "[GNUPG:] IMPORT_OK 0 " + Fpr1,
                "[GNUPG:] IMPORT_OK 16 " + Fpr1);

            Assert.AreEqual(Import.ContainsPrivateKey, op.ImportedKeys[0].Import);
        }

        [DataTestMethod]
        [DataRow(1, Import.NewKey)]
        [DataRow(2, Import.NewUserIds)]
        [DataRow(4, Import.NewSignatures)]
        [DataRow(8, Import.NewSubKeys)]
        [DataRow(14, Import.NewUserIds | Import.NewSignatures | Import.NewSubKeys)]
        [DataRow(0, Import.Unchanged)]
        public void Flags_AreMapped(int flag, Import expected)
        {
            GpgImportKey op = Feed("[GNUPG:] IMPORT_OK " + flag + " " + Fpr1);
            Assert.AreEqual(expected, op.ImportedKeys[0].Import);
        }

        [TestMethod]
        public void NoStatusLines_LeavesResultEmpty()
        {
            GpgImportKey op = Feed("gpg: some informational output");
            Assert.AreEqual(0, op.ImportedKeys.Count);
            Assert.IsNull(op.Result);
            Assert.IsNull(op.FingerPrint);
            Assert.AreEqual(Import.None, op.Import);
        }

        [TestMethod]
        public void MalformedImportOk_IsIgnored()
        {
            GpgImportKey op = Feed(
                "[GNUPG:] IMPORT_OK",
                "[GNUPG:] IMPORT_OK x " + Fpr1,
                "[GNUPG:] IMPORT_OK 1 not-a-fingerprint");
            Assert.AreEqual(0, op.ImportedKeys.Count);
        }

        [TestMethod]
        public void ImportRes_FromOlderGpgWithFewerFields_Parses()
        {
            GpgImportKey op = Feed("[GNUPG:] IMPORT_RES 3 0 3 0 0");
            Assert.AreEqual(3, op.Result.Count);
            Assert.AreEqual(3, op.Result.Imported);
            Assert.AreEqual(0, op.Result.NotImported);
        }
    }
}
