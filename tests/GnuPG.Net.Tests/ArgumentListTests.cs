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
using System.Linq;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// gpg arguments are built as a list, so every value (paths, key IDs, extra arguments)
    /// reaches gpg as exactly one argument.
    /// </summary>
    [TestClass]
    public class ArgumentListTests
    {
        private static readonly KeyId Key = new KeyId("0123456789ABCDEF");

        [TestMethod]
        public void BuildArguments_PutsCommonOptionsThenExtraThenOperationArguments()
        {
            var op = new GpgVersion
            {
                Options = new GpgOptions { HomeDir = "/home/with space", ExtraArguments = { "--trust-model", "always" } },
            };

            List<string> args = op.BuildArguments(op.Arguments());

            CollectionAssert.AreEqual(new[]
            {
                "--status-fd=1",
                "--homedir", "/home/with space",
                "--command-fd=0", "--no-verbose", "--no-greeting", "--no-secmem-warning", "--no-tty",
                "--display-charset", "utf-8",
                "--trust-model", "always",
                "--version",
            }, args);
        }

        [TestMethod]
        public void BuildArguments_KeepsOperationStatusFd()
        {
            var op = new GpgListPublicKeys(new[] { Key });
            List<string> args = op.BuildArguments(op.Arguments());

            Assert.IsFalse(args.Contains("--status-fd=1"));
            Assert.AreEqual(1, args.Count(a => a == "--status-fd=2"));
            Assert.AreEqual(Key.ToString(), args.Last());
        }

        [TestMethod]
        public void BuildArguments_ToleratesNullExtraArguments()
        {
            var op = new GpgVersion { Options = new GpgOptions { ExtraArguments = null } };
            CollectionAssert.Contains(op.BuildArguments(op.Arguments()), "--version");
        }

        [TestMethod]
        public void ExtraArgument_WithSpacesStaysOneArgument()
        {
            var op = new GpgVersion { Options = new GpgOptions { ExtraArguments = { "--comment", "two words" } } };
            List<string> args = op.BuildArguments(op.Arguments());

            int i = args.IndexOf("--comment");
            Assert.AreEqual("two words", args[i + 1]);
        }

        [TestMethod]
        public void Encrypt_ArgumentsAreOneElementPerValue()
        {
            var op = new GpgEncrypt("in file.txt", "out \"file\".gpg", true, false, Key, new[] { Key }, CipherAlgorithm.None);

            CollectionAssert.AreEqual(new[]
            {
                "--output", "out \"file\".gpg",
                "--armor",
                "--sign", "--local-user", Key.ToString(),
                "--encrypt", "--recipient", Key.ToString(),
                "in file.txt",
            }, op.Arguments());
        }

        [TestMethod]
        public void LoadPhoto_ViewerCommandIsOneArgument()
        {
            List<string> args = new GpgLoadPhoto(Key, 2).Arguments();

            int i = args.IndexOf("--photo-viewer");
            StringAssert.EndsWith(args[i + 1], "echo %I");
            Assert.IsFalse(args[i + 1].Contains("\""));
            CollectionAssert.AreEqual(new[] { "--edit-key", Key.ToString(), "uid", "2", "showphoto", "quit" }, args.Skip(i + 2).ToArray());
        }

        [TestMethod]
        public void DeleteKeys_EachKeyIsOneArgument()
        {
            var other = new KeyId("FEDCBA9876543210");
            CollectionAssert.AreEqual(
                new[] { "--delete-secret-and-public-key", Key.ToString(), other.ToString() },
                new GpgDeleteKeys(new[] { Key, other }, false).Arguments());
        }

        [TestMethod]
        public void JoinArguments_RealProcessReceivesEachElement()
        {
            // The netstandard2.0 path: Arguments is one string built by JoinArguments.
            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows)
                || !System.IO.File.Exists("/usr/bin/printf"))
                Assert.Inconclusive("Needs /usr/bin/printf (Unix).");

            var values = new[] { "[%s]\n", "plain", "with space", "evil\" --output /tmp/x \"", "back\\slash\\", "" };
            var psi = new ProcessStartInfo("/usr/bin/printf", Utils.JoinArguments(values))
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
            };
            using (var p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                Assert.AreEqual(string.Concat(values.Skip(1).Select(v => "[" + v + "]\n")), output);
            }
        }
    }
}
