#region License
/*
    Copyright (c) 2011 Jimmy Gilles <jimmygilles@gmail.com>
    Modified by GnuPG.Net contributors, 2026: safe escaping of file paths passed to gpg (EscapePath),
    cross-platform process-tree kill instead of taskkill.exe, JPEG detection without System.Drawing.
 
    This file is part of GpgApi.

    GpgApi is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, version 3 of the License.

    GpgApi is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with GpgApi. If not, see <http://www.gnu.org/licenses/>.
*/
#endregion License

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace GpgApi
{
    internal static class Utils
    {
        /// <summary>
        /// Kills a process and, where the platform allows it, all processes it started.
        /// </summary>
        public static void KillProcessTree(Process process)
        {
#if NETCOREAPP3_0_OR_GREATER
            process.Kill(entireProcessTree: true);
#else
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                ProcessStartInfo info = new ProcessStartInfo
                {
                    FileName = "taskkill.exe",
                    Arguments = String.Concat("/F /T /PID ", process.Id.ToString(CultureInfo.InvariantCulture)),
                    CreateNoWindow = true,
                    UseShellExecute = false
                };

                using (Process taskkill = Process.Start(info))
                {
                    taskkill.WaitForExit();
                }
            }
            else
            {
                process.Kill();
            }
#endif
        }

        /// <summary>
        /// True when running on Windows.
        /// </summary>
        public static Boolean IsWindows
        {
            get { return RuntimeInformation.IsOSPlatform(OSPlatform.Windows); }
        }

        public static Boolean IsValidPath(String path)
        {
            try
            {
                new FileInfo(path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Joins arguments into a single command line, quoting each one with <see cref="EscapePath"/>
        /// so that every element reaches the process as exactly one argument. Used on targets
        /// without <c>ProcessStartInfo.ArgumentList</c>.
        /// </summary>
        /// <param name="arguments">The arguments to join.</param>
        /// <returns>The command line.</returns>
        public static String JoinArguments(IEnumerable<String> arguments)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            if (arguments == null)
                return String.Empty;

            foreach (String argument in arguments)
            {
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(EscapePath(argument));
            }

            return sb.ToString();
        }

        /// <summary>
        /// Quotes a value so it is passed to gpg as exactly one argument.
        /// Uses the MSVCRT/CommandLineToArgvW rules, which .NET also applies when splitting
        /// <see cref="ProcessStartInfo.Arguments"/> on Linux and macOS. Embedded quotes and
        /// trailing backslashes are escaped, so a file name cannot inject extra gpg options.
        /// </summary>
        /// <param name="path">The path to escape.</param>
        /// <returns>The escaped path.</returns>
        public static String EscapePath(String path)
        {
            if (path == null)
                return "\"\"";

            if (path.IndexOf('\0') != -1)
                throw new ArgumentException("Arguments may not contain NUL characters.", "path");

            System.Text.StringBuilder sb = new System.Text.StringBuilder(path.Length + 2);
            sb.Append('"');

            Int32 backslashes = 0;
            foreach (Char c in path)
            {
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }

                if (c == '"')
                {
                    // Double the backslashes before a quote, then escape the quote itself.
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(c);
                }

                backslashes = 0;
            }

            // Backslashes before the closing quote must be doubled.
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static String UnescapeGpgString(String s)
        {
            s = s.Replace("\\x3a", ":");
            s = s.Replace("\\x5c", "\\");
            return s;
        }

        /// <summary>
        /// Checks whether an image is a jpeg image or not.
        /// </summary>
        /// <param name="filename">The name of the image to checks.</param>
        /// <returns>True if the image is jpeg; otherwise it returns false.</returns>
        public static Boolean IsJpegImage(String filename)
        {
            try
            {
                using (FileStream stream = File.OpenRead(filename))
                {
                    Byte[] header = new Byte[3];
                    return stream.Read(header, 0, 3) == 3 && IsJpegHeader(header);
                }
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Checks the JPEG start-of-image marker (FF D8 FF).
        /// </summary>
        public static Boolean IsJpegHeader(Byte[] bytes)
        {
            return bytes != null && bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        }

        /// <summary>
        /// Method for converting a UNIX timestamp to a regular
        /// System.DateTime value (and also to the current local time)
        /// </summary>
        /// <param name="timestamp">value to be converted</param>
        /// <returns>converted DateTime in string format</returns>
        public static DateTime ConvertTimestamp(Double timestamp)
        {
            //create a new DateTime value based on the Unix Epoch
            DateTime converted = new DateTime(1970, 1, 1, 0, 0, 0, 0);
            
            //add the timestamp to the value
            DateTime newDateTime = converted.AddSeconds(timestamp);

            //return the value in string format
            return newDateTime.ToLocalTime();
        }

        /// <summary>
        /// Gpg uses this format:
        /// "User Name (user comment) &lt;username@username.com&gt;"
        /// This method splits this string and returns each parts separately.
        /// </summary>
        public static void SplitUserInfo(String userInfo, out Name name, out Email email, out String comment)
        {
            name = null;
            email = null;
            comment = null;

            String tmp_name = null;
            String tmp_email = null;
            String tmp_comment = null;

            // ----------------------------------

            if (userInfo.EndsWith(">", StringComparison.Ordinal))
            {
                Int32 pos = userInfo.LastIndexOf('<');
                tmp_email = userInfo.Substring(pos + 1, userInfo.Length - pos - 2);
                userInfo = userInfo.Substring(0, pos).Trim();
            }

            if (userInfo.EndsWith(")", StringComparison.Ordinal))
            {
                Int32 pos = userInfo.LastIndexOf('(');
                tmp_comment = userInfo.Substring(pos + 1, userInfo.Length - pos - 2);
                userInfo = userInfo.Substring(0, pos).Trim();
            }

            tmp_name = userInfo.Trim();

            // ----------------------------------

            if (!Email.IsValid(tmp_email))
            {
                tmp_comment = tmp_email + " " + tmp_comment;
                tmp_email = null;
            }

            if (!Name.IsValid(tmp_name))
            {
                tmp_comment = tmp_name + " " + tmp_comment;
                tmp_name = null;
            }

            // ----------------------------------

            if (tmp_name != null)
                name = new Name(tmp_name);

            if (tmp_email != null)
                email = new Email(tmp_email);

            comment = tmp_comment;
        }
    }
}
