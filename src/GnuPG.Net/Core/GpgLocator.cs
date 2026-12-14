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

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GnuPG.Net
{
    /// <summary>
    /// Finds the gpg executable and its version on Windows, macOS and Linux.
    /// </summary>
    public static class GpgLocator
    {
        /// <summary>Environment variable that, when set, overrides gpg discovery.</summary>
        public const string PathEnvironmentVariable = "GPG_PATH";

        private static readonly ConcurrentDictionary<string, Version?> VersionCache =
            new ConcurrentDictionary<string, Version?>(StringComparer.Ordinal);

        private static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        /// <summary>
        /// Returns the full path to gpg, or null if it cannot be found.
        /// Search order: <c>GPG_PATH</c> environment variable, the <c>PATH</c>, then well-known install locations.
        /// </summary>
        public static string? Find()
        {
            string? fromEnv = Environment.GetEnvironmentVariable(PathEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv))
                return fromEnv;

            foreach (string candidate in Candidates())
            {
                if (File.Exists(candidate))
                    return candidate;
            }

            return null;
        }

        private static IEnumerable<string> Candidates()
        {
            string[] names = IsWindows ? new[] { "gpg.exe", "gpg2.exe" } : new[] { "gpg", "gpg2" };

            string? path = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(path))
            {
                foreach (string dir in path!.Split(Path.PathSeparator))
                {
                    if (string.IsNullOrWhiteSpace(dir))
                        continue;
                    foreach (string name in names)
                        yield return Path.Combine(dir.Trim('"'), name);
                }
            }

            if (IsWindows)
            {
                foreach (string variable in new[] { "ProgramFiles", "ProgramFiles(x86)" })
                {
                    string? root = Environment.GetEnvironmentVariable(variable);
                    if (string.IsNullOrEmpty(root))
                        continue;
                    yield return Path.Combine(root, "GnuPG", "bin", "gpg.exe");
                    yield return Path.Combine(root, "Gpg4win", "bin", "gpg.exe");
                    yield return Path.Combine(root, "GNU", "GnuPG", "gpg.exe");
                    yield return Path.Combine(root, "GNU", "GnuPG", "gpg2.exe");
                }
            }
            else
            {
                foreach (string dir in new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin", "/bin", "/opt/local/bin", "/usr/local/MacGPG2/bin" })
                {
                    foreach (string name in names)
                        yield return Path.Combine(dir, name);
                }
            }
        }

        /// <summary>
        /// Returns the version of the gpg executable at <paramref name="exePath"/>, or null if it cannot be determined.
        /// The result is cached per path.
        /// </summary>
        public static Version? GetVersion(string exePath)
        {
            if (exePath == null)
                throw new ArgumentNullException(nameof(exePath));

            return VersionCache.GetOrAdd(exePath, ReadVersion);
        }

        private static Version? ReadVersion(string exePath)
        {
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "--version",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                };

                using (Process? process = Process.Start(info))
                {
                    if (process == null)
                        return null;
                    string? firstLine = process.StandardOutput.ReadLine();
                    process.StandardOutput.ReadToEnd();
                    process.WaitForExit(10000);
                    return ParseVersionLine(firstLine);
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Parses the first line of <c>gpg --version</c>, e.g. <c>gpg (GnuPG) 2.4.5</c>.
        /// </summary>
        internal static Version? ParseVersionLine(string? line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return null;

            string last = line!.Trim();
            int pos = last.LastIndexOf(' ');
            if (pos != -1)
                last = last.Substring(pos + 1);

            // Strip suffixes such as "2.5.0-beta".
            int dash = last.IndexOfAny(new[] { '-', '+', '_' });
            if (dash != -1)
                last = last.Substring(0, dash);

            return Version.TryParse(last, out Version? version) ? version : null;
        }
    }
}
