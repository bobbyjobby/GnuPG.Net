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

        internal const String StaticSettingsObsoleteMessage =
            "Process-wide static settings affect every operation. Set GpgOptions on each instance (GpgInterface.Options or new GpgClient(options)) instead.";

        internal const String SynchronizationContextObsoleteMessage =
            "Marshalling callbacks with SynchronizationContext.Send from the gpg worker thread can deadlock a UI app that blocks on the result. " +
            "Use RunAsync and await it; continuations then resume on the caller's context.";

        /// <summary>
        /// Process-wide default path to the gpg executable, used when <see cref="Options"/> does not set one.
        /// When both are null, gpg is located automatically with <see cref="GpgLocator.Find"/>.
        /// </summary>
        /// <remarks>Obsolete: use <see cref="GpgOptions.ExePath"/> instead.</remarks>
        [Obsolete(StaticSettingsObsoleteMessage)]
        public static String ExePath { get; set; }

        /// <summary>
        /// Process-wide default GnuPG home directory, used when <see cref="Options"/> does not set one.
        /// </summary>
        /// <remarks>Obsolete: use <see cref="GpgOptions.HomeDir"/> instead.</remarks>
        [Obsolete(StaticSettingsObsoleteMessage)]
        public static String HomeDir { get; set; }

        /// <summary>
        /// When set, events, passphrase callbacks and <c>ExecuteAsync</c> completions are marshalled to this
        /// context with <see cref="System.Threading.SynchronizationContext.Send"/>. Null by default.
        /// </summary>
        /// <remarks>
        /// Obsolete: <c>Send</c> blocks the gpg worker thread until the context runs the callback, so a UI
        /// thread that waits on the operation (for example with <c>.Result</c>) deadlocks. Use
        /// <see cref="RunAsync"/> with <c>await</c> instead, and marshal inside your own callbacks if needed.
        /// </remarks>
        [Obsolete(SynchronizationContextObsoleteMessage)]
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
        /// Per-operation settings (gpg path, home directory, timeout). Unset values fall back to the
        /// obsolete static <see cref="ExePath"/> and <see cref="HomeDir"/>, then to automatic discovery.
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

        internal GpgInterface()
        {
            AskPassphrase = null;
            LogWriter = null;
        }

        // ----------------------------------------------------------------------------------------

        /// <summary>
        /// Runs <paramref name="callback"/> on the calling thread, or on the obsolete static
        /// <see cref="SynchronizationContext"/> when one has been set (legacy behaviour).
        /// </summary>
        private static void InvokeCallback(Action callback)
        {
#pragma warning disable CS0618 // Legacy opt-in marshalling; removed together with the static.
            SynchronizationContext context = SynchronizationContext;
#pragma warning restore CS0618

            if (context == null)
                callback();
            else
                context.Send(delegate { callback(); }, null);
        }

        // internal AND protected
        internal void EmitEvent(GpgInterfaceResult result)
        {
            Log(result.Status.ToString());

            GpgInterfaceEventHandler handler = GpgInterfaceEvent;
            if (handler == null)
                return;

            InvokeCallback(delegate { handler(this, result); });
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

            InvokeCallback(ask);

            _tries++;

            return result;
        }

        // ----------------------------------------------------------------------------------------

        /// <summary>
        /// Runs gpg on a background thread and returns a task that completes with the result.
        /// Cancelling <paramref name="cancellationToken"/> stops gpg and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        public Task<GpgInterfaceResult> RunAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.Factory.StartNew(delegate
            {
                using (cancellationToken.Register(Abort))
                {
                    GpgInterfaceResult result = Execute();
                    cancellationToken.ThrowIfCancellationRequested();
                    return result;
                }
            }, cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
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

                InvokeCallback(delegate { completed(result); });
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
                lock (_alreadyUsedLock)
                {
                    if (_alreadyUsed)
                        throw new GpgInterfaceAlreadyUsed();
                    _alreadyUsed = true;
                }

                ResolveExecutable();

                _outputEventWait = new ManualResetEvent(false);
                _abortedEventWait = new ManualResetEvent(_aborted);
                _exitedEventWait = new ManualResetEvent(false);

                Log("Execute " + this);

                result = GpgInterfaceResult.Started;
                EmitEvent(result);

                result = BeforeStartProcess();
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
                    {
                        Log(output.Str);
                        result = ProcessLine(output.Str);

                        if (result.Status == GpgInterfaceStatus.Success)
                            continue;

                        EmitEvent(result);

                        if (result.Status == GpgInterfaceStatus.Error)
                        {
                            _aborted = true;
                            break;
                        }
                    }

                    if (_processExited && _outputThread == null)
                        break;
                }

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
        }

        private void ResolveExecutable()
        {
#pragma warning disable CS0618 // The obsolete statics remain a fallback until they are removed.
            String exePath = (Options != null ? Options.ExePath : null) ?? ExePath ?? GpgLocator.Find();
#pragma warning restore CS0618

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
#pragma warning disable CS0618 // The obsolete statics remain a fallback until they are removed.
            String homeDir = (Options != null ? Options.HomeDir : null) ?? HomeDir;
#pragma warning restore CS0618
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
