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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// Tests for how <see cref="GpgInterface.RunAsync"/> drives the gpg process (issue 15: async I/O on .NET 8).
    /// A shell script stands in for gpg so timing and output can be controlled; these run on Unix only.
    /// </summary>
    [TestClass]
    public class AsyncRunTests
    {
        private sealed class FakeOperation : GpgInterface
        {
            public readonly ConcurrentQueue<string> Lines = new ConcurrentQueue<string>();
            public Func<string, GpgInterfaceResult> OnLine { get; set; }

            internal override string Arguments() => "--fake";

            internal override GpgInterfaceResult ProcessLine(string line)
            {
                Lines.Enqueue(line);
                return OnLine != null ? OnLine(line) : GpgInterfaceResult.Success;
            }
        }

        private static readonly List<string> Scripts = new List<string>();

        [ClassCleanup]
        public static void Cleanup()
        {
            foreach (string s in Scripts)
                try { File.Delete(s); } catch { /* best effort */ }
        }

        /// <summary>Writes a fake gpg that reports version 2.4.0 and otherwise runs <paramref name="body"/>.</summary>
        private static string FakeGpg(string body)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                Assert.Inconclusive("Fake gpg scripts need a Unix shell.");

            string path = Path.Combine(Path.GetTempPath(), "fakegpg-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            File.WriteAllText(path,
                "#!/bin/sh\n" +
                "case \"$*\" in *--version*) echo 'gpg (GnuPG) 2.4.0'; exit 0;; esac\n" +
                body + "\n");
#if NET7_0_OR_GREATER
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
#endif
            lock (Scripts)
                Scripts.Add(path);
            return path;
        }

        private static FakeOperation NewOp(string exe, TimeSpan? timeout = null)
        {
            return new FakeOperation { Options = new GpgOptions { ExePath = exe, Timeout = timeout } };
        }

        [TestMethod]
        public async Task RunAsync_ProcessesEveryLine_IncludingUnterminatedLast()
        {
            string exe = FakeGpg(
                "printf '[GNUPG:] ONE\\n[GNUPG:] TW'; sleep 0.2; printf 'O\\n'; printf '[GNUPG:] THREE'");
            FakeOperation op = NewOp(exe);

            GpgInterfaceResult result = await op.RunAsync();

            Assert.AreEqual(GpgInterfaceStatus.Success, result.Status);
            CollectionAssert.AreEqual(new[] { "[GNUPG:] ONE", "[GNUPG:] TWO", "[GNUPG:] THREE" }, op.Lines.ToArray());
        }

        [TestMethod]
        public async Task RunAsync_TimesOut_AndStopsGpg()
        {
            FakeOperation op = NewOp(FakeGpg("echo '[GNUPG:] START'; exec sleep 30"), TimeSpan.FromSeconds(1));

            Stopwatch sw = Stopwatch.StartNew();
            GpgInterfaceResult result = await op.RunAsync();

            Assert.AreEqual(GpgInterfaceStatus.Error, result.Status);
            Assert.AreEqual(GpgInterfaceMessage.Timeout, result.Message);
            Assert.IsTrue(sw.Elapsed < TimeSpan.FromSeconds(15), "Timeout took " + sw.Elapsed);
        }

        [TestMethod]
        public async Task RunAsync_CancelledWhileRunning_ThrowsPromptly()
        {
            FakeOperation op = NewOp(FakeGpg("exec sleep 30"));
            using (var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500)))
            {
                Stopwatch sw = Stopwatch.StartNew();
                await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => op.RunAsync(cts.Token));
                Assert.IsTrue(sw.Elapsed < TimeSpan.FromSeconds(15), "Cancellation took " + sw.Elapsed);
            }
        }

        [TestMethod]
        public async Task Abort_WhileRunning_GivesUserAbort()
        {
            FakeOperation op = NewOp(FakeGpg("echo '[GNUPG:] START'; exec sleep 30"));
            op.OnLine = _ =>
            {
                Task.Run(op.Abort);
                return GpgInterfaceResult.Success;
            };

            Stopwatch sw = Stopwatch.StartNew();
            GpgInterfaceResult result = await op.RunAsync();

            Assert.AreEqual(GpgInterfaceStatus.Error, result.Status);
            Assert.AreEqual(GpgInterfaceMessage.Aborted, result.Message);
            Assert.IsTrue(sw.Elapsed < TimeSpan.FromSeconds(15), "Abort took " + sw.Elapsed);
        }

        [TestMethod]
        public async Task ErrorFromProcessLine_StopsGpgWithoutWaitingForExit()
        {
            FakeOperation op = NewOp(FakeGpg("echo '[GNUPG:] BAD'; echo '[GNUPG:] NEVER'; exec sleep 30"));
            var error = new GpgInterfaceResult(GpgInterfaceStatus.Error, GpgInterfaceMessage.DataError);
            op.OnLine = line => line.EndsWith("BAD") ? error : GpgInterfaceResult.Success;

            Stopwatch sw = Stopwatch.StartNew();
            GpgInterfaceResult result = await op.RunAsync();

            Assert.AreSame(error, result);
            CollectionAssert.AreEqual(new[] { "[GNUPG:] BAD" }, op.Lines.ToArray());
            Assert.IsTrue(sw.Elapsed < TimeSpan.FromSeconds(15), "Run took " + sw.Elapsed);
        }

#if NET8_0_OR_GREATER
        [TestMethod]
        public async Task RunAsync_ConcurrentOperations_DoNotEachHoldThreads()
        {
            const int count = 32;
            string exe = FakeGpg("sleep 3");

            // Warm up the pool and version cache so they don't count as growth.
            await NewOp(exe, TimeSpan.FromSeconds(30)).RunAsync();

            int before = Process.GetCurrentProcess().Threads.Count;
            Task<GpgInterfaceResult>[] runs = Enumerable.Range(0, count)
                .Select(_ => NewOp(exe, TimeSpan.FromSeconds(30)).RunAsync())
                .ToArray();

            await Task.Delay(1500);
            int during = Process.GetCurrentProcess().Threads.Count;

            GpgInterfaceResult[] results = await Task.WhenAll(runs);
            Assert.IsTrue(results.All(r => r.Status == GpgInterfaceStatus.Success));

            // The thread-per-operation design added two threads per run (64 here).
            Assert.IsTrue(during - before < count, $"Thread count grew from {before} to {during} for {count} runs.");
        }
#endif

        [TestMethod]
        public void LineSplitter_SplitsOnLfAndAfterCr_AcrossChunks()
        {
            var splitter = new LineSplitter();
            byte[] a = Encoding.UTF8.GetBytes("one\ntw");
            byte[] b = Encoding.UTF8.GetBytes("o\r\nthree\rfour");
            splitter.Append(a, a.Length);
            splitter.Append(b, b.Length);
            splitter.Flush();

            var lines = new List<string>();
            while (splitter.TryTake(out byte[] line))
                lines.Add(Encoding.UTF8.GetString(line));

            CollectionAssert.AreEqual(new[] { "one\n", "two\r\n", "three\r", "four" }, lines);
        }
    }
}
