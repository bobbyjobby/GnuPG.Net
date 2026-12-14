#region License
/*
    Copyright (c) 2011 Jimmy Gilles <jimmygilles@gmail.com>
    Modified by GnuPG.Net contributors, 2026: cross-platform process handling,
    per-instance options, gpg auto-discovery, GnuPG 2.1+ loopback pinentry,
    Task-based RunAsync with cancellation and timeout, removal of Thread.Abort.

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
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GpgApi
{
    public delegate void GpgInterfaceEventHandler(GpgInterface sender, GpgInterfaceResult result);

    public abstract class GpgInterface
    {
        private sealed class GpgOutput
        {
            public String Str { get; private set; }

            public GpgOutput(Byte[] val)
            {
                Str = Encoding.UTF8.GetString(val);
                Str = Str.Replace("\r\n", "").Replace("\n", "");
            }
        }

        private static readonly Version LoopbackPinentryVersion = new Version(2, 1);

        /// <summary>
        /// Default absolute path to the GPG executable, used when <see cref="Options"/> does not set one.
        /// When both are null, gpg is located automatically with <see cref="GpgLocator.Find"/>.
        /// </summary>
        public static String ExePath { get; set; }

        /// <summary>
        /// Default GnuPG home directory, used when <see cref="Options"/> does not set one.
        /// </summary>
        public static String HomeDir { get; set; }

        public static SynchronizationContext SynchronizationContext { get; set; }

        public event GpgInterfaceEventHandler GpgInterfaceEvent;

        /// <summary>
        /// Called when gpg needs a passphrase. Return null or an empty string to abort.
        /// </summary>
        public Func<AskPassphraseInfo, SecureString> AskPassphrase { get; set; }

        /// <summary>
        /// Plain-string alternative to <see cref="AskPassphrase"/>, used when <see cref="AskPassphrase"/> is null.
        /// <see cref="SecureString"/> is not recommended for new development on modern .NET.
        /// </summary>
        public Func<AskPassphraseInfo, String> PassphraseProvider { get; set; }

        public TextWriter LogWriter { get; set; }

        /// <summary>
        /// Per-operation settings. When null, the static <see cref="ExePath"/> and <see cref="HomeDir"/> are used.
        /// </summary>
        public GpgOptions Options { get; set; }

        /// <summary>The gpg executable used for the current run (resolved before gpg starts).</summary>
        internal String ResolvedExePath { get; private set; }

        /// <summary>The gpg version used for the current run, or null if unknown.</summary>
        internal Version ResolvedVersion { get; private set; }

        /// <summary>True when running against GnuPG 2.1 or later ("modern" gpg).</summary>
        internal Boolean IsModernGpg
        {
            get { return ResolvedVersion != null && ResolvedVersion >= LoopbackPinentryVersion; }
        }

        private const Int32 PassphraseMaxTries = 3;
        private Process _process = null;
        private volatile Boolean _aborted = false;
        private volatile Boolean _timedOut = false;
        private volatile Boolean _processExited = false;
        private Boolean _alreadyUsed = false;
        private readonly Object _alreadyUsedLock = new Object();
        private Int32 _tries = 0;
        private Thread _outputThread = null;
        private ConcurrentQueue<GpgOutput> _output = new ConcurrentQueue<GpgOutput>();

        private EventWaitHandle _outputEventWait = null;
        private EventWaitHandle _abortedEventWait = null;
        private EventWaitHandle _exitedEventWait = null;
#if NET8_0_OR_GREATER
        private volatile CancellationTokenSource _abortCts = null;
#endif

        static GpgInterface()
        {
            ExePath = null;
            SynchronizationContext = null;
        }

        internal GpgInterface()
        {
            AskPassphrase = null;
            LogWriter = null;
        }

        // ----------------------------------------------------------------------------------------

        // internal AND protected
        internal void EmitEvent(GpgInterfaceResult result)
        {
            Log(result.Status.ToString());

            if (GpgInterfaceEvent == null)
                return;

            if (SynchronizationContext == null)
                GpgInterfaceEvent(this, result);
            else
                SynchronizationContext.Send(delegate { GpgInterfaceEvent(this, result); }, null);
        }

        // internal AND protected
        internal SecureString InternalAskPassphrase(String userid, Boolean isnewpassphrase = false, Boolean issymmetric = false)
        {
            AskPassphraseInfo info = new AskPassphraseInfo(userid, isnewpassphrase, issymmetric, issymmetric ? 1 : PassphraseMaxTries - _tries);

            SecureString result = null;

            Action ask = delegate
            {
                if (AskPassphrase != null)
                {
                    result = AskPassphrase(info);
                }
                else if (PassphraseProvider != null)
                {
                    String text = PassphraseProvider(info);
                    result = String.IsNullOrEmpty(text) ? null : GetSecureStringFromString(text);
                }
            };

            if (SynchronizationContext == null)
                ask();
            else
                SynchronizationContext.Send(delegate { ask(); }, null);

            _tries++;

            return result;
        }

        // ----------------------------------------------------------------------------------------

        /// <summary>
        /// Runs gpg and returns a task that completes with the result.
        /// Cancelling <paramref name="cancellationToken"/> stops gpg and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        /// <remarks>
        /// On .NET 8+ gpg's output is read with async I/O, so no thread is held while gpg runs.
        /// On netstandard2.0 the operation runs on a dedicated background thread.
        /// </remarks>
        public Task<GpgInterfaceResult> RunAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

#if NET8_0_OR_GREATER
            // Task.Run only moves the synchronous start-up (locating gpg, starting the process) off the
            // caller's thread; the rest awaits I/O and holds no thread.
            return Task.Run(async delegate
            {
                GpgInterfaceResult result = await ExecuteCoreAsync(cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }, cancellationToken);
#else
            return Task.Factory.StartNew(delegate
            {
                using (cancellationToken.Register(Abort))
                {
                    GpgInterfaceResult result = Execute();
                    cancellationToken.ThrowIfCancellationRequested();
                    return result;
                }
            }, cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
#endif
        }

        [Obsolete("Use RunAsync(CancellationToken) instead.")]
        public void ExecuteAsync()
        {
#pragma warning disable CS0618
            ExecuteAsync(null);
#pragma warning restore CS0618
        }

        [Obsolete("Use RunAsync(CancellationToken) instead.")]
        public void ExecuteAsync(Action<GpgInterfaceResult> completed)
        {
            Thread thread = new Thread(delegate()
            {
                GpgInterfaceResult result = Execute();

                if (completed == null)
                    return;

                if (SynchronizationContext == null)
                    completed(result);
                else
                    SynchronizationContext.Send(delegate { completed(result); }, null);
            });

            thread.Name = ToString();
            thread.IsBackground = true;
            thread.Start();
        }

        public GpgInterfaceResult Execute()
        {
            GpgInterfaceResult result = null;

            try
            {
                MarkUsed();

                ResolveExecutable();

                _outputEventWait = new ManualResetEvent(false);
                _abortedEventWait = new ManualResetEvent(_aborted);
                _exitedEventWait = new ManualResetEvent(false);

                result = PrepareToStart();
                if (result.Status != GpgInterfaceStatus.Success)
                    return result;

                StartProcess();

                _outputThread = new Thread(OutputReader) { Name = ToString() + " - OutputReader", IsBackground = true };
                _outputThread.Start();

                TimeSpan? timeout = Options != null ? Options.Timeout : null;
                DateTime deadline = timeout.HasValue ? DateTime.UtcNow + timeout.Value : DateTime.MaxValue;
                WaitHandle[] handles = new WaitHandle[] { _outputEventWait, _abortedEventWait, _exitedEventWait };

                while (true)
                {
                    Int32 wait = Timeout.Infinite;
                    if (timeout.HasValue)
                    {
                        Double remaining = (deadline - DateTime.UtcNow).TotalMilliseconds;
                        wait = remaining <= 0 ? 0 : (Int32)Math.Min(remaining, Int32.MaxValue);
                    }

                    if (WaitHandle.WaitAny(handles, wait) == WaitHandle.WaitTimeout)
                    {
                        _timedOut = true;
                        _aborted = true;
                    }

                    if (_aborted)
                        break;

                    if (_processExited)
                    {
                        if (_outputThread != null)
                            _outputThread.Join();
                        _outputThread = null;
                    }

                    _outputEventWait.Reset();

                    GpgOutput output;
                    while (!_aborted && _output.TryDequeue(out output))
                        result = HandleLine(output.Str);

                    if (_processExited && _outputThread == null)
                        break;
                }

                result = Finish(result, timeout);
            }
            catch (Exception e)
            {
                result = new GpgInterfaceResult(GpgInterfaceStatus.Error, GpgInterfaceMessage.None, e);
                EmitEvent(result);
            }
            finally
            {
                CleanUp();
            }

            return result;
        }

#if NET8_0_OR_GREATER
        /// <summary>
        /// Async counterpart of <see cref="Execute"/>: reads gpg's status output with async stream reads
        /// and waits for exit with <see cref="Process.WaitForExitAsync"/>, so no thread is blocked.
        /// Abort, cancellation and timeout all stop gpg by killing it, which ends the pending read.
        /// </summary>
        private async Task<GpgInterfaceResult> ExecuteCoreAsync(CancellationToken cancellationToken)
        {
            GpgInterfaceResult result = null;
            TimeSpan? timeout = Options != null ? Options.Timeout : null;
            CancellationTokenSource timeoutCts = null;
            CancellationTokenSource stopCts = null;
            CancellationTokenRegistration stopRegistration = default(CancellationTokenRegistration);

            try
            {
                MarkUsed();

                ResolveExecutable();

                result = PrepareToStart();
                if (result.Status != GpgInterfaceStatus.Success)
                    return result;

                timeoutCts = timeout.HasValue ? new CancellationTokenSource(timeout.Value) : new CancellationTokenSource();
                stopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
                _abortCts = stopCts;
                if (_aborted)
                    stopCts.Cancel(); // Abort() raced with the assignment above.

                StartProcess();

                Process process = _process;
                CancellationTokenSource timeoutSource = timeoutCts;
                stopRegistration = stopCts.Token.Register(delegate
                {
                    if (!_aborted && timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                        _timedOut = true;
                    _aborted = true;

                    // Closing gpg's stdout completes the pending read below.
                    try
                    {
                        if (!process.HasExited)
                            Utils.KillProcessTree(process);
                    }
                    catch
                    {
                        // Already gone.
                    }
                });

                Stream stdout = process.StandardOutput.BaseStream;
                Byte[] buffer = new Byte[1024];
                LineSplitter splitter = new LineSplitter();

                while (!_aborted)
                {
                    Int32 count = await stdout.ReadAsync(buffer, 0, buffer.Length, CancellationToken.None).ConfigureAwait(false);
                    if (count == 0)
                    {
                        splitter.Flush();
                        DrainLines(splitter, ref result);
                        break;
                    }

                    splitter.Append(buffer, count);
                    DrainLines(splitter, ref result);
                }

                if (!_aborted)
                {
                    try
                    {
                        await process.WaitForExitAsync(stopCts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        // Aborted, cancelled or timed out while gpg was shutting down.
                    }
                }

                result = Finish(result, timeout);
            }
            catch (Exception e)
            {
                result = new GpgInterfaceResult(GpgInterfaceStatus.Error, GpgInterfaceMessage.None, e);
                EmitEvent(result);
            }
            finally
            {
                // Disposing the registration waits for a running kill callback before the process is disposed.
                stopRegistration.Dispose();
                _abortCts = null;
                if (stopCts != null)
                    stopCts.Dispose();
                if (timeoutCts != null)
                    timeoutCts.Dispose();
                CleanUp();
            }

            return result;
        }

        private void DrainLines(LineSplitter splitter, ref GpgInterfaceResult result)
        {
            Byte[] line;
            while (!_aborted && splitter.TryTake(out line))
                result = HandleLine(new GpgOutput(line).Str);
        }
#endif

        private void MarkUsed()
        {
            lock (_alreadyUsedLock)
            {
                if (_alreadyUsed)
                    throw new GpgInterfaceAlreadyUsed();
                _alreadyUsed = true;
            }
        }

        /// <summary>
        /// Emits Started and runs <see cref="BeforeStartProcess"/>. Returns Success when gpg should be started;
        /// any other result has already been emitted and should be returned as is.
        /// </summary>
        private GpgInterfaceResult PrepareToStart()
        {
            Log("Execute " + this);

            EmitEvent(GpgInterfaceResult.Started);

            GpgInterfaceResult result = BeforeStartProcess();
            if (result.Status != GpgInterfaceStatus.Success)
            {
                EmitEvent(result);
                return result;
            }

            if (_aborted)
            {
                result = GpgInterfaceResult.UserAbort;
                EmitEvent(result);
                return result;
            }

            return GpgInterfaceResult.Success;
        }

        private void StartProcess()
        {
            _process = GetProcess(Arguments());
            _process.Exited += delegate(Object sender, EventArgs args)
            {
                _processExited = true;
                EventWaitHandle exited = _exitedEventWait;
                try { if (exited != null) exited.Set(); } catch (ObjectDisposedException) { }
            };
            _process.EnableRaisingEvents = true;

            _process.Start();
            _process.BeginErrorReadLine();
        }

        /// <summary>Logs and processes one status line; an Error result aborts the run.</summary>
        private GpgInterfaceResult HandleLine(String line)
        {
            Log(line);
            GpgInterfaceResult result = ProcessLine(line);

            if (result.Status != GpgInterfaceStatus.Success)
            {
                EmitEvent(result);

                if (result.Status == GpgInterfaceStatus.Error)
                    _aborted = true;
            }

            return result;
        }

        private GpgInterfaceResult Finish(GpgInterfaceResult result, TimeSpan? timeout)
        {
            if (_timedOut)
            {
                result = new GpgInterfaceResult(GpgInterfaceStatus.Error, GpgInterfaceMessage.Timeout, timeout);
                EmitEvent(result);
            }
            else if (!_aborted)
            {
                result = GpgInterfaceResult.Success;
                EmitEvent(result);
            }
            else if (result.Status != GpgInterfaceStatus.Error)
            {
                result = GpgInterfaceResult.UserAbort;
                EmitEvent(result);
            }

            Log("Exit");
            return result;
        }

        /// <summary>
        /// Aborts the current action. Safe to call before, during or after execution.
        /// </summary>
        public void Abort()
        {
            _aborted = true;

            EventWaitHandle aborted = _abortedEventWait;
            try
            {
                if (aborted != null)
                    aborted.Set();
            }
            catch (ObjectDisposedException)
            {
                // Already finished.
            }

#if NET8_0_OR_GREATER
            CancellationTokenSource abortCts = _abortCts;
            try
            {
                if (abortCts != null)
                    abortCts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already finished.
            }
#endif
        }

        private void ResolveExecutable()
        {
            String exePath = (Options != null ? Options.ExePath : null) ?? ExePath ?? GpgLocator.Find();

            if (String.IsNullOrEmpty(exePath))
                throw new FileNotFoundException(
                    "Could not find the gpg executable. Install GnuPG, add it to PATH, set the " +
                    GpgLocator.PathEnvironmentVariable + " environment variable, or set GpgOptions.ExePath.");

            if (!File.Exists(exePath))
                throw new FileNotFoundException("The gpg executable was not found.", exePath);

            ResolvedExePath = exePath;
            ResolvedVersion = GpgLocator.GetVersion(exePath);
        }

        private void CleanUp()
        {
            // Killing gpg closes its stdout, which lets the reader thread finish on its own.
            // (Thread.Abort is not supported on .NET Core / .NET 5+.)
            KillProcess();

            if (_outputThread != null)
            {
                _outputThread.Join(TimeSpan.FromSeconds(5));
                _outputThread = null;
            }

            _output = null;

            if (_outputEventWait != null)
            {
                _outputEventWait.Dispose();
                _outputEventWait = null;
            }

            if (_abortedEventWait != null)
            {
                _abortedEventWait.Dispose();
                _abortedEventWait = null;
            }

            if (_exitedEventWait != null)
            {
                _exitedEventWait.Dispose();
                _exitedEventWait = null;
            }

            GC.SuppressFinalize(this);
        }

        private void KillProcess()
        {
            if (_process == null)
                return;

            try
            {
                if (!_process.HasExited)
                    Utils.KillProcessTree(_process);
            }
            catch
            {
                // Do nothing
            }

            _process.Dispose();
            _process = null;
        }

        /// <summary>
        /// Destructor
        /// </summary>
        ~GpgInterface()
        {
            CleanUp();
        }

        // internal AND protected
        internal void Log(String str, Boolean error = false)
        {
            try
            {
                if (LogWriter != null)
                {
                    LogWriter.WriteLine((error ? "[Error] - " : String.Empty) + ToString() + " - " + str);
                }
            }
            catch
            {
                // Do Nothing
            }
        }

        // internal AND protected
        internal void ResetTries()
        {
            _tries = 0;
        }

        // internal AND protected
        internal Boolean IsMaxTries()
        {
            return _tries >= PassphraseMaxTries;
        }

        // internal AND protected
        internal static Boolean GNUCheck(ref String line)
        {
            if (line != null && line.StartsWith("[GNUPG:] ", StringComparison.Ordinal))
            {
                line = line.Substring(9);
                return true;
            }

            return false;
        }

        // internal AND protected
        internal static GpgKeyword GetKeyword(ref String line)
        {
            String name = line;

            Int32 pos = name.IndexOf(' ');
            if (pos != -1)
                name = name.Substring(0, pos);

            GpgKeyword keyword;
            if (Enum.TryParse(name, out keyword))
            {
                line = pos == -1 ? String.Empty : line.Substring(pos + 1);
                return keyword;
            }

            return GpgKeyword.None;
        }

        // ----------------------------------------------------------------------------------------

        // internal AND protected
        internal virtual String Arguments()
        {
            return null;
        }

        // internal AND protected
        internal virtual GpgInterfaceResult BeforeStartProcess()
        {
            return GpgInterfaceResult.Success;
        }

        // internal AND protected
        internal virtual GpgInterfaceResult ProcessLine(String line)
        {
            return GpgInterfaceResult.Success;
        }

        // internal AND protected
        internal void WriteLine(Object str)
        {
            if (_process != null)
                _process.StandardInput.WriteLine(str);
        }

        // internal AND protected
        internal void WritePassword(SecureString password)
        {
            if (_process == null)
                return;

            if (!password.IsReadOnly())
                throw new GpgApiException("The SecureString \"password\" must be readonly");

            using (SecureStringToCharArrayMarshaler m = new SecureStringToCharArrayMarshaler(password))
            {
                _process.StandardInput.Write(m.Value);
                _process.StandardInput.WriteLine();
            }
        }

        internal Boolean IsNullOrEmpty(SecureString str)
        {
            return str == null || str.Length == 0;
        }

        /// <summary>
        /// This method is here just for conveniences.
        /// You will lose all the benefit of a SecureString if you use this method.
        /// </summary>
        /// <param name="s">The string to convert.</param>
        /// <returns>A SecureString that can be used in GpgApi.</returns>
        public static SecureString GetSecureStringFromString(String s)
        {
            SecureString secureString = new SecureString();
            for (Int32 i = 0; i < s.Length; ++i)
                secureString.AppendChar(s[i]);
            secureString.MakeReadOnly();
            return secureString;
        }

        // ----------------------------------------------------------------------------------------

        private Process GetProcess(String arguments)
        {
            String homeDir = (Options != null ? Options.HomeDir : null) ?? HomeDir;
            if (String.IsNullOrWhiteSpace(homeDir))
                homeDir = String.Empty;
            else
                homeDir = "--homedir " + Utils.EscapePath(homeDir) + " ";

            // GnuPG 2.1+ asks for passphrases through gpg-agent/pinentry. Loopback mode routes the
            // request back to us (GET_HIDDEN passphrase.enter on the status fd), which is what the
            // command-fd protocol below relies on.
            String pinentry = IsModernGpg ? "--pinentry-mode loopback " : String.Empty;

            String extra = Options != null && !String.IsNullOrWhiteSpace(Options.ExtraArguments)
                ? Options.ExtraArguments.Trim() + " "
                : String.Empty;

            arguments = (arguments.Contains("--status-fd=") ? "" : "--status-fd=1 ")
                      + homeDir
                      + pinentry
                      + "--command-fd=0 --no-verbose --no-greeting --no-secmem-warning --no-tty --display-charset utf-8 "
                      + extra
                      + arguments;

            ProcessStartInfo info = new ProcessStartInfo
            {
                FileName = ResolvedExePath,
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true
            };

#if NETCOREAPP2_1_OR_GREATER
            info.StandardInputEncoding = new UTF8Encoding(false);
#endif

            Process process = new Process { StartInfo = info };
            process.ErrorDataReceived += ErrorDataReceived;

            return process;
        }

        // internal AND protected
        internal static String EncodeString(String str)
        {
            return Encoding.Default.GetString(Encoding.UTF8.GetBytes(str));
        }

        private void OutputReader()
        {
            try
            {
                ReadOutput();
            }
            catch (Exception e)
            {
                // The process was killed or disposed while reading; nothing more to read.
                Log("OutputReader stopped: " + e.Message, true);
            }
        }

        private void ReadOutput()
        {
            Boolean isempty = false;
            MemoryStream stream = new MemoryStream();
            Byte[] bytes = new Byte[1024];
            Byte last = 0;
            Stream stdout = _process.StandardOutput.BaseStream;

            while (!_processExited || !isempty)
            {
                Int32 count = stdout.Read(bytes, 0, bytes.Length);
                if (count > 0)
                {
                    for (Int32 i = 0; i < count; ++i)
                    {
                        isempty = false;

                        Byte b = bytes[i];

                        if (b == 10)
                            stream.WriteByte(b);

                        if (b == 10 || last == 13)
                        {
                            Enqueue(stream);
                            stream.Position = 0;
                            stream.SetLength(0);
                        }

                        if (b != 10)
                            stream.WriteByte(b);

                        last = b;
                    }
                }
                else
                {
                    isempty = true;

                    if (last == 10)
                    {
                        Enqueue(stream);
                        stream.Position = 0;
                        stream.SetLength(0);
                        last = 0;
                    }

                    // End of stream: gpg closed stdout.
                    if (count == 0 && _process.HasExited)
                        break;
                }
            }

            if (stream.Length > 0)
                Enqueue(stream);
        }

        private void Enqueue(MemoryStream stream)
        {
            ConcurrentQueue<GpgOutput> queue = _output;
            EventWaitHandle wait = _outputEventWait;
            if (queue == null || wait == null)
                return;

            queue.Enqueue(new GpgOutput(MemoryStreamToBytesArray(stream)));
            try { wait.Set(); } catch (ObjectDisposedException) { }
        }

        private static Byte[] MemoryStreamToBytesArray(MemoryStream stream)
        {
            stream.SetLength(stream.Position);
            return stream.ToArray();
        }

        private void ErrorDataReceived(Object sender, DataReceivedEventArgs e)
        {
            if (e.Data != null)
                Log(e.Data, true);
        }
    }
}
