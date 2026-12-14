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
using System.Diagnostics;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    [TestClass]
    public class ModernisationUnitTests
    {
        [TestMethod]
        public void GpgInterface_Types_HaveNoFinalizer()
        {
            // Issue #14: finalizers must not touch managed objects (Process, wait handles);
            // Execute already cleans up in its finally block.
            foreach (Type type in typeof(GpgInterface).Assembly.GetTypes())
            {
                if (!typeof(GpgInterface).IsAssignableFrom(type))
                    continue;

                System.Reflection.MethodInfo finalizer = type.GetMethod(
                    "Finalize",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);

                Assert.IsNull(finalizer, type.FullName + " declares a finalizer.");
            }
        }

        [DataTestMethod]
        [DataRow("gpg (GnuPG) 2.4.5", "2.4.5")]
        [DataRow("gpg (GnuPG) 2.2.27", "2.2.27")]
        [DataRow("gpg (GnuPG) 1.4.23", "1.4.23")]
        [DataRow("gpg (GnuPG/MacGPG2) 2.2.41", "2.2.41")]
        [DataRow("gpg (GnuPG) 2.5.0-beta123", "2.5.0")]
        public void ParseVersionLine_Parses(string line, string expected)
        {
            Assert.AreEqual(new Version(expected), GpgLocator.ParseVersionLine(line));
        }

        [DataTestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("not a version")]
        public void ParseVersionLine_ReturnsNullForGarbage(string line)
        {
            Assert.IsNull(GpgLocator.ParseVersionLine(line));
        }

        [TestMethod]
        public void IsJpegHeader_DetectsJpegMagicBytes()
        {
            Assert.IsTrue(Utils.IsJpegHeader(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }));
            Assert.IsFalse(Utils.IsJpegHeader(new byte[] { 0x89, 0x50, 0x4E, 0x47 })); // PNG
            Assert.IsFalse(Utils.IsJpegHeader(new byte[] { 0xFF, 0xD8 }));
            Assert.IsFalse(Utils.IsJpegHeader(null));
        }

        [TestMethod]
        public void ToDays_MinValueMeansNoExpiry()
        {
            Assert.AreEqual(0, GpgConvert.ToDays(DateTime.MinValue));
            Assert.AreEqual(0, GpgConvert.ToDays(DateTime.MaxValue));
            Assert.AreEqual(10, GpgConvert.ToDays(DateTime.Today.AddDays(10)));
        }

        [TestMethod]
        public void GpgOptions_CloneIsIndependent()
        {
            var a = new GpgOptions { HomeDir = "/a", ExtraArguments = "--x" };
            var b = a.Clone();
            b.HomeDir = "/b";
            Assert.AreEqual("/a", a.HomeDir);
            Assert.AreEqual("--x", b.ExtraArguments);
        }
    
        [DataTestMethod]
        [DataRow("simple.txt")]
        [DataRow("with space.txt")]
        [DataRow("evil\" --output /tmp/pwned \".txt")]
        [DataRow(@"C:\dir\file.txt")]
        [DataRow(@"C:\dir with space\")]
        [DataRow("trailing\\\"quote")]
        [DataRow("")]
        public void EscapePath_RoundTripsAsSingleArgument(string value)
        {
            string[] args = SplitLikeDotNet("--before " + Utils.EscapePath(value) + " --after");
            CollectionAssert.AreEqual(new[] { "--before", value, "--after" }, args);
        }

        [DataTestMethod]
        [DataRow("with space.txt")]
        [DataRow("evil\" --output /tmp/pwned \".txt")]
        [DataRow("trailing\\\"quote\\")]
        [DataRow("tab\tand 'single' quotes")]
        public void EscapePath_RealProcessReceivesOneArgument(string value)
        {
            // End-to-end: let .NET split Arguments and hand argv to a real program, as it does for gpg.
            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows)
                || !System.IO.File.Exists("/usr/bin/printf"))
                Assert.Inconclusive("Needs /usr/bin/printf (Unix).");

            var psi = new ProcessStartInfo("/usr/bin/printf", "\"[%s]\\n\" " + Utils.EscapePath(value))
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
            };
            using (var p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                Assert.AreEqual("[" + value + "]\n", output);
            }
        }

        // Mirrors the MSVCRT rules .NET uses for ProcessStartInfo.Arguments on every OS.
        private static string[] SplitLikeDotNet(string cmd)
        {
            var result = new System.Collections.Generic.List<string>();
            var cur = new System.Text.StringBuilder();
            bool inQuotes = false, any = false;
            for (int i = 0; i < cmd.Length; i++)
            {
                char c = cmd[i];
                if (c == '\\')
                {
                    int n = 0;
                    while (i < cmd.Length && cmd[i] == '\\') { n++; i++; }
                    if (i < cmd.Length && cmd[i] == '"')
                    {
                        cur.Append('\\', n / 2);
                        if (n % 2 == 1) cur.Append('"');
                        else { inQuotes = !inQuotes; any = true; }
                    }
                    else
                    {
                        cur.Append('\\', n);
                        i--;
                    }
                    continue;
                }
                if (c == '"') { inQuotes = !inQuotes; any = true; continue; }
                if (!inQuotes && char.IsWhiteSpace(c))
                {
                    if (cur.Length > 0 || any) { result.Add(cur.ToString()); cur.Clear(); any = false; }
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0 || any) result.Add(cur.ToString());
            return result.ToArray();
        }
    }
}
