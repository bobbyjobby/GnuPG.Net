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
    [TestClass]
    public class ErrorOutputTests
    {
        [TestMethod]
        public void AddErrorOutput_KeepsOnlyTheMostRecentLines()
        {
            var operation = new GpgListPublicKeys();
            int total = GpgInterface.MaxErrorOutputLines + 5;

            for (int i = 0; i < total; i++)
                operation.AddErrorOutput("gpg: line " + i);

            var lines = operation.GetErrorOutput();
            Assert.AreEqual(GpgInterface.MaxErrorOutputLines, lines.Count);
            Assert.AreEqual("gpg: line 5", lines.First());
            Assert.AreEqual("gpg: line " + (total - 1), lines.Last());
        }

        [TestMethod]
        public void AddErrorOutput_IgnoresBlankLines()
        {
            var operation = new GpgListPublicKeys();
            operation.AddErrorOutput("");
            operation.AddErrorOutput("   ");
            operation.AddErrorOutput(null);

            Assert.AreEqual(0, operation.GetErrorOutput().Count);
        }

        [TestMethod]
        public void NewResult_HasEmptyErrorOutput()
        {
            var result = new GpgInterfaceResult(GpgInterfaceStatus.Error, GpgInterfaceMessage.DataError);
            Assert.IsNotNull(result.ErrorOutput);
            Assert.AreEqual(0, result.ErrorOutput.Count);
        }

        [TestMethod]
        public void WithErrorOutput_CopiesWithoutChangingSharedResult()
        {
            var lines = new[] { "gpg: decryption failed: No secret key" };
            GpgInterfaceResult copy = GpgInterfaceResult.UserAbort.WithErrorOutput(lines);

            Assert.AreNotSame(GpgInterfaceResult.UserAbort, copy);
            Assert.AreEqual(GpgInterfaceResult.UserAbort.Status, copy.Status);
            Assert.AreEqual(GpgInterfaceResult.UserAbort.Message, copy.Message);
            CollectionAssert.AreEqual(lines, copy.ErrorOutput.ToArray());
            Assert.AreEqual(0, GpgInterfaceResult.UserAbort.ErrorOutput.Count);
        }

        [TestMethod]
        public void GpgOperationException_MessageIncludesErrorOutput()
        {
            var result = new GpgInterfaceResult(GpgInterfaceStatus.Error, GpgInterfaceMessage.DataError)
                .WithErrorOutput(new[] { "gpg: no valid OpenPGP data found.", "gpg: decrypt_message failed: Unknown system error" });

            var ex = new GpgOperationException("Decrypt", result);

            StringAssert.StartsWith(ex.Message, "Decrypt failed: DataError");
            StringAssert.Contains(ex.Message, "gpg: no valid OpenPGP data found.");
            StringAssert.Contains(ex.Message, "gpg: decrypt_message failed: Unknown system error");
        }

        [TestMethod]
        public void GpgOperationException_MessageUnchangedWithoutErrorOutput()
        {
            var result = new GpgInterfaceResult(GpgInterfaceStatus.Error, GpgInterfaceMessage.DataError);
            var ex = new GpgOperationException("Decrypt", result);

            Assert.AreEqual("Decrypt failed: DataError", ex.Message);
        }
    }
}
