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
using System.IO;
using System.Runtime.InteropServices;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// A throwaway GnuPG home directory so integration tests never touch the developer's real keyring.
    /// </summary>
    public sealed class TestGpgHome : IDisposable
    {
        private static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        public const string Passphrase = "correct horse battery staple";

        public string Path { get; }
        public string GpgPath { get; }
        public GpgOptions Options { get; }
        public GpgClient Client { get; }

        private TestGpgHome(string gpgPath)
        {
            GpgPath = gpgPath;

            // Keep the path short: gpg-agent's socket lives here and Unix socket paths are limited (~104 chars on macOS).
            string root = IsWindows ? System.IO.Path.GetTempPath() : "/tmp";
            Path = System.IO.Path.Combine(root, "gpgnet-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(Path);
            TryChmod700(Path);

            // Allow loopback pinentry explicitly (default on 2.2+, harmless otherwise).
            File.WriteAllText(System.IO.Path.Combine(Path, "gpg-agent.conf"), "allow-loopback-pinentry\n");

            Options = new GpgOptions
            {
                ExePath = gpgPath,
                HomeDir = Path,
                Timeout = TimeSpan.FromMinutes(2),
                ExtraArguments = "--trust-model always",
            };
            Client = new GpgClient(Options);
        }

        /// <summary>Creates a temp home, or marks the test inconclusive when gpg is not installed.</summary>
        public static TestGpgHome Create()
        {
            string gpg = GpgLocator.Find();
            if (gpg == null)
                Assert.Inconclusive("gpg was not found (install GnuPG or set GPG_PATH); skipping integration test.");
            return new TestGpgHome(gpg);
        }

        public string NewFile(string name, string contents = null)
        {
            string file = System.IO.Path.Combine(Path, name);
            if (contents != null)
                File.WriteAllText(file, contents);
            return file;
        }

        public void Dispose()
        {
            // Stop the per-homedir gpg-agent so it doesn't outlive the test run.
            KillAgent();

            try { Directory.Delete(Path, true); } catch { /* best effort */ }
        }

        /// <summary>
        /// Stops this home's gpg-agent, which also clears its passphrase cache. gpg starts a new agent when it next needs one.
        /// </summary>
        public void KillAgent()
        {
            string gpgconf = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(GpgPath) ?? "", IsWindows ? "gpgconf.exe" : "gpgconf");
            if (File.Exists(gpgconf))
            {
                try
                {
                    using (var p = Process.Start(new ProcessStartInfo(gpgconf, "--homedir \"" + Path + "\" --kill all") { UseShellExecute = false, CreateNoWindow = true }))
                        p?.WaitForExit(10000);
                }
                catch
                {
                    // Best effort.
                }
            }
        }

        private static void TryChmod700(string dir)
        {
#if NET7_0_OR_GREATER
            if (IsWindows)
                return;
            try
            {
                File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
            catch
            {
                // gpg only warns about unsafe permissions.
            }
#endif
        }
    }
}
