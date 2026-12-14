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
using System.IO;
using System.Text;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    [TestClass]
    public class OutputReaderTest
    {
        // A stream that counts Read calls and fails if it is read again after end of stream.
        private sealed class CountingStream : MemoryStream
        {
            public Int32 ReadsAfterEnd { get; private set; }
            private Boolean _ended;

            public CountingStream(Byte[] data) : base(data) { }

            public override Int32 Read(Byte[] buffer, Int32 offset, Int32 count)
            {
                if (_ended)
                {
                    ReadsAfterEnd++;
                    if (ReadsAfterEnd > 10)
                        throw new InvalidOperationException("Reader kept polling after end of stream.");
                }

                Int32 read = base.Read(buffer, offset, count);
                if (read == 0)
                    _ended = true;
                return read;
            }
        }

        private static List<String> ReadAll(String text, out CountingStream stream)
        {
            stream = new CountingStream(Encoding.UTF8.GetBytes(text));
            List<String> lines = new List<String>();
            GpgInterface.ReadLines(stream, s => lines.Add(Encoding.UTF8.GetString(s.ToArray())));
            return lines;
        }

        [TestMethod]
        public void ReadLines_StopsAtEndOfStream()
        {
            CountingStream stream;
            ReadAll("[GNUPG:] NEWSIG\n[GNUPG:] GOODSIG ABC\n", out stream);
            Assert.AreEqual(0, stream.ReadsAfterEnd);
        }

        [TestMethod]
        public void ReadLines_EmptyStream_ReturnsImmediately()
        {
            CountingStream stream;
            List<String> lines = ReadAll(String.Empty, out stream);
            Assert.AreEqual(0, stream.ReadsAfterEnd);
            Assert.AreEqual(0, lines.Count);
        }

        [TestMethod]
        public void ReadLines_SplitsLines()
        {
            CountingStream stream;
            List<String> lines = ReadAll("one\ntwo\r\nthree", out stream);
            CollectionAssert.AreEqual(new[] { "one\n", "two\r\n", "three" }, lines);
        }

        [TestMethod]
        public void ReadLines_FinalNewline_EmitsTrailingEmptyLine()
        {
            CountingStream stream;
            List<String> lines = ReadAll("one\n", out stream);
            CollectionAssert.AreEqual(new[] { "one\n", String.Empty }, lines);
        }
    }
}
