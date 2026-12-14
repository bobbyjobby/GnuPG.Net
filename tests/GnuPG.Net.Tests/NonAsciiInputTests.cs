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
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// Text we send to gpg's command fd (names, comments, passphrases) must reach gpg as UTF-8 on every
    /// target framework. On .NET Framework, Process.StandardInput defaults to the ANSI code page.
    /// </summary>
    [TestClass]
    public class NonAsciiInputTests
    {
        private const string UnicodeName = "Zoë Ünïcødé";
        private const string UnicodeComment = "café – 日本語 ✓";
        private const string UnicodePassphrase = "pässwörd – ключ – 鍵 ✓";

        [TestMethod]
        public void EncodeLine_IsUtf8WithoutBomFollowedByNewLine()
        {
            byte[] expected = new UTF8Encoding(false).GetBytes(UnicodePassphrase + Environment.NewLine);
            CollectionAssert.AreEqual(expected, GpgInterface.EncodeLine(UnicodePassphrase.ToCharArray()));
        }

        [TestMethod]
        public void EncodeLine_NullOrEmpty_IsJustNewLine()
        {
            byte[] expected = Encoding.ASCII.GetBytes(Environment.NewLine);
            CollectionAssert.AreEqual(expected, GpgInterface.EncodeLine(null));
            CollectionAssert.AreEqual(expected, GpgInterface.EncodeLine(new char[0]));
        }

        [TestMethod]
        [TestCategory("Integration")]
        public async Task GenerateKey_WithNonAsciiNameAndComment_RoundTrips()
        {
            using (TestGpgHome home = TestGpgHome.Create())
            {
                var name = new Name(UnicodeName);
                var email = new Email("unicode@example.com");
                string fingerprint = await home.Client.GenerateKeyAsync(name, email, UnicodePassphrase, UnicodeComment, KeyAlgorithm.RsaRsa, 2048);

                IList<Key> keys = await home.Client.ListPublicKeysAsync();
                Key key = keys.Single(k => k.FingerPrint == fingerprint);

                Assert.AreEqual(UnicodeName, key.UserInfos[0].Name.ToString());
                Assert.AreEqual(UnicodeComment, key.UserInfos[0].Comment);
            }
        }

        [TestMethod]
        [TestCategory("Integration")]
        public async Task SymmetricEncrypt_WithNonAsciiPassphrase_DecryptsWithUtf8PassphraseOutsideTheLibrary()
        {
            using (TestGpgHome home = TestGpgHome.Create())
            {
                string plain = home.NewFile("plain.txt", "unicode passphrase");
                string encrypted = plain + ".gpg";
                string decrypted = plain + ".out";

                await home.Client.EncryptFileSymmetricAsync(plain, encrypted, UnicodePassphrase);

                // Decrypt with gpg directly, feeding the passphrase as UTF-8 bytes. A round trip through the
                // library alone would pass even if both directions garbled the passphrase the same way.
                DecryptWithRawPassphrase(home, encrypted, decrypted, new UTF8Encoding(false).GetBytes(UnicodePassphrase + "\n"));

                Assert.AreEqual(File.ReadAllText(plain), File.ReadAllText(decrypted));
            }
        }

        private static void DecryptWithRawPassphrase(TestGpgHome home, string input, string output, byte[] passphrase)
        {
            var info = new ProcessStartInfo
            {
                FileName = home.GpgPath,
                Arguments = "--homedir \"" + home.Path + "\" --batch --yes --no-symkey-cache --pinentry-mode loopback --passphrase-fd 0"
                          + " --output \"" + output + "\" --decrypt \"" + input + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using (Process process = Process.Start(info))
            {
                Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                Task<string> stderr = process.StandardError.ReadToEndAsync();

                Stream stdin = process.StandardInput.BaseStream;
                stdin.Write(passphrase, 0, passphrase.Length);
                stdin.Flush();
                stdin.Close();

                Assert.IsTrue(process.WaitForExit(120000), "gpg --decrypt timed out.");
                Assert.AreEqual(0, process.ExitCode, "gpg --decrypt failed: " + stderr.Result + stdout.Result);
            }
        }
    }
}
