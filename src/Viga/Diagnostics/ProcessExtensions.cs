using System.Buffers;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Viga.Diagnostics;

/// <summary>
///     Static extension members on <see cref="Process" />: run a program and capture its output, and check
///     which processes are running. Call them as <c>Process.RunAsync(...)</c>.
/// </summary>
public static class ProcessExtensions
{
    private static readonly SearchValues<char> CmdMetacharacters = SearchValues.Create("\"&|<>^%!\r\n");

    extension(Process)
    {
        /// <summary>
        ///     Runs a program without a window, waits for it to exit and captures its output. See
        ///     <see cref="RunAsync(string, IEnumerable{string}, CancellationToken)" />.
        /// </summary>
        /// <param name="fileName">The program to run, as a path or a name found on the <c>PATH</c>.</param>
        /// <param name="arguments">The arguments, one item per argument.</param>
        /// <returns>The exit code and the captured output.</returns>
        /// <exception cref="ArgumentException">
        ///     <paramref name="fileName" /> is null or empty, or it is <c>cmd.exe</c> or a batch file and an
        ///     argument contains characters that <c>cmd.exe</c> interprets.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="arguments" /> or one of its items is null.</exception>
        /// <exception cref="System.ComponentModel.Win32Exception">The program could not be started.</exception>
        public static Task<ProcessRunResult> RunAsync(string fileName, IEnumerable<string> arguments)
        {
            return Process.RunAsync(fileName, arguments, CancellationToken.None);
        }

        /// <summary>
        ///     Runs a process described by <paramref name="startInfo" /> and waits for it to exit. See
        ///     <see cref="RunAsync(ProcessStartInfo, CancellationToken)" />.
        /// </summary>
        /// <param name="startInfo">How to start the process.</param>
        /// <returns>The exit code and the captured output.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="startInfo" /> is null.</exception>
        /// <exception cref="System.ComponentModel.Win32Exception">The process could not be started.</exception>
        public static Task<ProcessRunResult> RunAsync(ProcessStartInfo startInfo)
        {
            return Process.RunAsync(startInfo, CancellationToken.None);
        }

        /// <summary>
        ///     Runs a program without a window, waits for it to exit and captures its standard output and
        ///     error. Each argument is passed as one argument, quoted for the standard C runtime parsing that
        ///     most programs use, so values with spaces or quotes cannot inject extra arguments there.
        /// </summary>
        /// <remarks>
        ///     <c>cmd.exe</c> and batch files (<c>.bat</c>, <c>.cmd</c>) do not follow those rules: an argument
        ///     such as <c>x" &amp; del ...</c> would run a second command. On Windows, when the program is one
        ///     of them, arguments that contain <c>"</c>, <c>&amp;</c>, <c>|</c>, <c>&lt;</c>, <c>&gt;</c>,
        ///     <c>^</c>, <c>%</c>, <c>!</c> or a line break are rejected with <see cref="ArgumentException" />, as
        ///     are those for a program name without an extension when the shell starts it, because the shell may
        ///     resolve it to a batch file. Arguments with a NUL character are rejected for every program, since
        ///     it would end the command line.
        ///     To pass such text on purpose, escape it for <c>cmd.exe</c> yourself and set
        ///     <see cref="ProcessStartInfo.Arguments" />. The check goes by file name, so a copy of
        ///     <c>cmd.exe</c> under another name is not recognized; never pass untrusted input to one. Batch
        ///     files also split an argument without spaces at <c>,</c>, <c>;</c> and <c>=</c>
        ///     (<c>a,b</c> arrives as <c>%1</c> and <c>%2</c>); that is not rejected.
        /// </remarks>
        /// <param name="fileName">The program to run, as a path or a name found on the <c>PATH</c>.</param>
        /// <param name="arguments">The arguments, one item per argument.</param>
        /// <param name="cancellationToken">Cancels the run and kills the process and its children.</param>
        /// <returns>The exit code and the captured output.</returns>
        /// <exception cref="ArgumentException">
        ///     <paramref name="fileName" /> is null or empty, or it is <c>cmd.exe</c> or a batch file and an
        ///     argument contains characters that <c>cmd.exe</c> interprets.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="arguments" /> or one of its items is null.</exception>
        /// <exception cref="System.ComponentModel.Win32Exception">The program could not be started (for example, it was not found).</exception>
        /// <exception cref="OperationCanceledException">The run was canceled.</exception>
        /// <example>
        ///     <code>
        ///     var result = await Process.RunAsync("git", ["log", "-1", "--format=%H"], cancellationToken);
        ///     if (result.Succeeded) { var commit = result.StandardOutput.Trim(); }
        ///     </code>
        /// </example>
        public static Task<ProcessRunResult> RunAsync(string fileName, IEnumerable<string> arguments,
            CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
            ArgumentNullException.ThrowIfNull(arguments);

            if (fileName.Contains('\0', StringComparison.Ordinal))
            {
                throw new ArgumentException("The file name contains a NUL character.", nameof(fileName));
            }

            var startInfo = new ProcessStartInfo(fileName);
            foreach (var argument in arguments)
            {
                ArgumentNullException.ThrowIfNull(argument, nameof(arguments));
                startInfo.ArgumentList.Add(argument);
            }

            ThrowIfUnsafeForCmd(startInfo, nameof(arguments));
            return RunCoreAsync(startInfo, cancellationToken);
        }

        /// <summary>
        ///     Runs a process described by <paramref name="startInfo" /> and waits for it to exit. Unless
        ///     <see cref="ProcessStartInfo.UseShellExecute" /> is set, it runs without a window and its standard
        ///     output and error are captured (this method sets the redirect properties). Output is read while
        ///     the process runs, so a chatty process cannot block on a full buffer. Items of
        ///     <see cref="ProcessStartInfo.ArgumentList" /> are checked as in
        ///     <see cref="RunAsync(string, IEnumerable{string}, CancellationToken)" /> when the program is
        ///     <c>cmd.exe</c> or a batch file, also with <see cref="ProcessStartInfo.UseShellExecute" />; a
        ///     <see cref="ProcessStartInfo.Arguments" /> string is passed as is.
        /// </summary>
        /// <param name="startInfo">
        ///     How to start the process. Set <see cref="ProcessStartInfo.UseShellExecute" /> and
        ///     <see cref="ProcessStartInfo.Verb" /> to open a document with its associated application; nothing
        ///     is captured then.
        /// </param>
        /// <param name="cancellationToken">Cancels the run and kills the process and its children.</param>
        /// <returns>
        ///     The exit code and the captured output. When the shell hands a document to an application that was
        ///     already running, no new process starts and the result is a success with exit code <c>0</c>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="startInfo" /> is null.</exception>
        /// <exception cref="ArgumentException">
        ///     <see cref="ProcessStartInfo.FileName" /> is empty or contains a NUL character, or the program is <c>cmd.exe</c> or a batch file and an item of
        ///     <see cref="ProcessStartInfo.ArgumentList" /> contains characters that <c>cmd.exe</c> interprets.
        /// </exception>
        /// <exception cref="System.ComponentModel.Win32Exception">The process could not be started.</exception>
        /// <exception cref="InvalidOperationException">
        ///     <see cref="ProcessStartInfo.UseShellExecute" /> is combined with a redirected stream or another
        ///     setting .NET does not allow with it.
        /// </exception>
        /// <exception cref="OperationCanceledException">The run was canceled, also before the process started.</exception>
        public static Task<ProcessRunResult> RunAsync(ProcessStartInfo startInfo, CancellationToken cancellationToken)
        {
            // Validated here, not in the async method, so bad arguments throw at the call instead of faulting
            // the returned task.
            ArgumentNullException.ThrowIfNull(startInfo);
            if (string.IsNullOrWhiteSpace(startInfo.FileName))
            {
                throw new ArgumentException("ProcessStartInfo.FileName is empty.", nameof(startInfo));
            }

            ThrowIfUnsafeForCmd(startInfo, nameof(startInfo));
            return RunCoreAsync(startInfo, cancellationToken);
        }

        /// <summary>
        ///     Counts the running processes with the given name on this computer.
        /// </summary>
        /// <param name="processName">The process name without extension, such as <c>notepad</c>.</param>
        /// <returns>The number of running processes with that name.</returns>
        /// <exception cref="ArgumentException"><paramref name="processName" /> is null or empty.</exception>
        public static int CountRunning(string processName)
        {
            ArgumentException.ThrowIfNullOrEmpty(processName);

            var processes = Process.GetProcessesByName(processName);
            DisposeAll(processes);
            return processes.Length;
        }

        /// <summary>
        ///     Determines whether at least one process with the given name is running on this computer.
        /// </summary>
        /// <param name="processName">The process name without extension, such as <c>notepad</c>.</param>
        /// <returns><see langword="true" /> if such a process is running.</returns>
        /// <exception cref="ArgumentException"><paramref name="processName" /> is null or empty.</exception>
        public static bool IsRunning(string processName)
        {
            return Process.CountRunning(processName) > 0;
        }

        /// <summary>
        ///     Determines whether another process with the same name as the current one is running, for
        ///     example to keep a desktop application single-instance. For a strict guarantee across users and
        ///     sessions, prefer a named <see cref="Mutex" />.
        /// </summary>
        /// <remarks>
        ///     The comparison is by process name only. An application started through the <c>dotnet</c> host
        ///     (<c>dotnet app.dll</c>, <c>dotnet run</c>) is named <c>dotnet</c>, so any other .NET process
        ///     (build servers, other applications) counts as another instance; publish an executable, or use a
        ///     named <see cref="Mutex" />, for those.
        /// </remarks>
        /// <returns><see langword="true" /> if another instance is running.</returns>
        public static bool IsAnotherInstanceRunning()
        {
            using var current = Process.GetCurrentProcess();
            var processes = Process.GetProcessesByName(current.ProcessName);
            try
            {
                return processes.Any(process => process.Id != current.Id);
            }
            finally
            {
                DisposeAll(processes);
            }
        }
    }

    private static async Task<ProcessRunResult> RunCoreAsync(ProcessStartInfo startInfo,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var capture = !startInfo.UseShellExecute;
        if (capture)
        {
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            startInfo.CreateNoWindow = true;
        }

        using var process = new Process();
        process.StartInfo = startInfo;
        if (!process.Start())
        {
            return new ProcessRunResult(0, string.Empty, string.Empty);
        }

        var output = capture ? process.StandardOutput.ReadToEndAsync(cancellationToken) : Task.FromResult(string.Empty);
        var error = capture ? process.StandardError.ReadToEndAsync(cancellationToken) : Task.FromResult(string.Empty);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return new ProcessRunResult(process.ExitCode, await output.ConfigureAwait(false),
                await error.ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            KillTree(process);
            throw;
        }
    }

    private static void KillTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception
                                              or AggregateException or NotSupportedException)
        {
            // Best effort: the process already exited, or part of the tree could not be killed. The
            // cancellation is what the caller must see, not this.
        }
    }

    private static void ThrowIfUnsafeForCmd(ProcessStartInfo startInfo, string paramName)
    {
        // A NUL ends the Windows command line and silently drops every later argument, for any program; in
        // the file name it hides the real extension ("x.bat\0.exe" starts x.bat).
        if (startInfo.FileName.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException("ProcessStartInfo.FileName contains a NUL character.", paramName);
        }

        for (var i = 0; i < startInfo.ArgumentList.Count; i++)
        {
            if (startInfo.ArgumentList[i].Contains('\0', StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    string.Create(CultureInfo.InvariantCulture, $"Argument {i} contains a NUL character."), paramName);
            }
        }

        // Also with UseShellExecute: .NET still joins ArgumentList into one command line for the shell.
        if (!OperatingSystem.IsWindows() || !IsCmdOrBatchFile(startInfo.FileName, startInfo.UseShellExecute))
        {
            return;
        }

        for (var i = 0; i < startInfo.ArgumentList.Count; i++)
        {
            if (startInfo.ArgumentList[i].AsSpan().IndexOfAny(CmdMetacharacters) >= 0)
            {
                throw new ArgumentException(
                    string.Create(CultureInfo.InvariantCulture,
                        $"Argument {i} contains characters that cmd.exe interprets (\" & | < > ^ % ! or a line break), so it could run other commands. Escape it for cmd.exe and set ProcessStartInfo.Arguments instead."),
                    paramName);
            }
        }
    }

    private static bool IsCmdOrBatchFile(string fileName, bool useShellExecute)
    {
        // Windows drops trailing dots and spaces from file names, so "cmd.exe." still starts cmd.exe.
        var name = Path.GetFileName(fileName.AsSpan().Trim().Trim('"')).TrimEnd(". ");
        return name.Equals("cmd", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase) ||
               Path.GetExtension(name).Equals(".bat", StringComparison.OrdinalIgnoreCase) ||
               Path.GetExtension(name).Equals(".cmd", StringComparison.OrdinalIgnoreCase) ||
               // The shell finds "build" as build.bat through PATHEXT; CreateProcess only tries ".exe".
               (useShellExecute && Path.GetExtension(name).IsEmpty);
    }

    private static void DisposeAll(Process[] processes)
    {
        foreach (var process in processes)
        {
            process.Dispose();
        }
    }
}
