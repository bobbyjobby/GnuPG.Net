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
using System.Security;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>How passphrase callbacks are chosen and turned into the text written to gpg.</summary>
    [TestClass]
    public class PassphraseTests
    {
        private static GpgDecrypt NewOperation() => new GpgDecrypt("in.gpg", "out.txt");

        private static SecureString ToSecureString(string s, bool readOnly)
        {
            var ss = new SecureString();
            foreach (char c in s)
                ss.AppendChar(c);
            if (readOnly)
                ss.MakeReadOnly();
            return ss;
        }

        [TestMethod]
        public void PassphraseProvider_IsUsed()
        {
            var op = NewOperation();
            op.PassphraseProvider = _ => "plain ünïcødé";
            CollectionAssert.AreEqual("plain ünïcødé".ToCharArray(), op.InternalAskPassphrase("user"));
        }

        [TestMethod]
        public void PassphraseProvider_WinsOverAskPassphrase()
        {
            var op = NewOperation();
            op.PassphraseProvider = _ => "from-provider";
            op.AskPassphrase = _ => { Assert.Fail("AskPassphrase should not be called when PassphraseProvider is set."); return null; };
            CollectionAssert.AreEqual("from-provider".ToCharArray(), op.InternalAskPassphrase("user"));
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void AskPassphrase_StillWorksForCompatibility(bool readOnly)
        {
            var op = NewOperation();
            op.AskPassphrase = _ => ToSecureString("legacy secret", readOnly);
            CollectionAssert.AreEqual("legacy secret".ToCharArray(), op.InternalAskPassphrase("user"));
        }

        [TestMethod]
        public void NullOrEmptyPassphrase_MeansAbort()
        {
            var op = NewOperation();
            Assert.IsNull(op.InternalAskPassphrase("user"), "No callback");

            op.PassphraseProvider = _ => null;
            Assert.IsTrue(GpgInterface.IsNullOrEmpty(op.InternalAskPassphrase("user")));
            op.PassphraseProvider = _ => "";
            Assert.IsTrue(GpgInterface.IsNullOrEmpty(op.InternalAskPassphrase("user")));

            op.PassphraseProvider = null;
            op.AskPassphrase = _ => null;
            Assert.IsTrue(GpgInterface.IsNullOrEmpty(op.InternalAskPassphrase("user")));
            op.AskPassphrase = _ => new SecureString();
            Assert.IsTrue(GpgInterface.IsNullOrEmpty(op.InternalAskPassphrase("user")));
        }

        [TestMethod]
        public void AskPassphraseInfo_IsPassedToCallback()
        {
            var op = NewOperation();
            AskPassphraseInfo seen = null;
            op.PassphraseProvider = info => { seen = info; return "x"; };
            op.InternalAskPassphrase("someone", isnewpassphrase: true);
            Assert.IsNotNull(seen);
            Assert.AreEqual("someone", seen.UserId);
            Assert.IsTrue(seen.IsNewPassphrase);
        }

        [TestMethod]
        public void WritePassword_ClearsTheBuffer()
        {
            var op = NewOperation();
            char[] password = "secret".ToCharArray();
            op.WritePassword(password); // No process: nothing is written, but the buffer is still cleared.
            CollectionAssert.AreEqual(new char[6], password);
        }
    }
}
