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
        public void ToDays_UtcDateComparesAgainstUtcToday()
        {
            DateTime now = new DateTime(2026, 12, 14, 23, 30, 0, DateTimeKind.Utc);
            Assert.AreEqual(1, GpgConvert.ToDays(new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc), now));
            Assert.AreEqual(10, GpgConvert.ToDays(new DateTime(2026, 12, 24, 18, 0, 0, DateTimeKind.Utc), now));
        }

        [TestMethod]
        public void ToDays_LocalDateComparesAgainstLocalToday()
        {
            DateTime now = DateTime.UtcNow;
            DateTime localToday = now.ToLocalTime().Date;
            Assert.AreEqual(10, GpgConvert.ToDays(localToday.AddDays(10), now));
            Assert.AreEqual(3, GpgConvert.ToDays(DateTime.SpecifyKind(localToday.AddDays(3), DateTimeKind.Unspecified), now));
        }

        [TestMethod]
        public void ToDays_RejectsTodayAndPastDates()
        {
            DateTime now = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
            // 0 days would make gpg create a key that never expires; negative days are invalid.
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GpgConvert.ToDays(new DateTime(2026, 12, 14, 23, 0, 0, DateTimeKind.Utc), now));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GpgConvert.ToDays(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), now));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GpgConvert.ToDays(DateTime.Today.AddDays(-1)));
        }

        [TestMethod]
        public void ExpirationInThePast_IsRejectedBeforeGpgStarts()
        {
            DateTime yesterday = DateTime.UtcNow.AddDays(-1);
            var e1 = Assert.ThrowsException<ArgumentOutOfRangeException>(
                () => new GpgChangeExpiration(new KeyId("0123456789ABCDEF"), yesterday));
            Assert.AreEqual("expirationDate", e1.ParamName);

            var e2 = Assert.ThrowsException<ArgumentOutOfRangeException>(
                () => new GpgGenerateKey(new Name("Test User"), new Email("test@example.com"), "", KeyAlgorithm.RsaRsa, 2048, yesterday));
            Assert.AreEqual("expirationDate", e2.ParamName);

            // "Never expires" is still accepted.
            new GpgChangeExpiration(new KeyId("0123456789ABCDEF"), DateTime.MaxValue);
            new GpgGenerateKey(new Name("Test User"), new Email("test@example.com"), "", KeyAlgorithm.RsaRsa, 2048, DateTime.MinValue);
        }

        [TestMethod]
        public void ConvertTimestamp_ReturnsUtc()
        {
            DateTime d = Utils.ConvertTimestamp(1765670400); // 2025-12-14T00:00:00Z
            Assert.AreEqual(DateTimeKind.Utc, d.Kind);
            Assert.AreEqual(new DateTime(2025, 12, 14, 0, 0, 0, DateTimeKind.Utc), d);
            Assert.AreEqual(GpgConvert.ToDate("1765670400"), d);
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
