using Hankeln.Commandline.Runner.Logging;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static Hankeln.Commandline.Runner.CommandlineResult;

namespace Hankeln.Commandline.Runner
{
  /// <summary>
  /// An Object defining and executing the Commandline
  /// </summary>
  public sealed class Commandline
  {
    /// <summary> The File to be executed </summary>
    public string FileName { get; }

    /// <summary> The Arguments to be given to the process on start </summary>
    public List<string> Arguments { get; }

    /// <summary> Options defining the behavior for the commandline </summary>
    public CommandlineOptions Options { get; }

    /// <summary> The logger used to log the process </summary>
    public ICommandlineLogging Logger { get; }

    internal Commandline(string fileName, List<string> arguments, CommandlineOptions options, ICommandlineLogging logger)
    {
      FileName = fileName;
      Arguments = arguments;
      Options = options;
      Logger = logger;
    }

    private async Task<CommandlineResult> RunInternAsync(CancellationToken cancellationToken)
    {
      var args = Arguments != null ? string.Join(" ", Arguments) : "";
      var info = new ProcessStartInfo
      {
        FileName = FileName,
        Arguments = args,
        RedirectStandardOutput = Options.WriteLog,
        RedirectStandardError = Options.WriteLog,
        UseShellExecute = false // needs to be false for std-redirect
      };

      if (Options.WorkingDirectory is not null)
        info.WorkingDirectory = Options.WorkingDirectory.FullName;

      foreach (var variable in Options.Environment)
      {
        if (variable.Value is null)
          info.Environment.Remove(variable.Key);
        else
          info.Environment[variable.Key] = variable.Value;
      }

      if (Options.WriteLog)
      {
        info.StandardOutputEncoding = Options.Encoding ?? Encoding.UTF8;
        info.StandardErrorEncoding = Options.Encoding ?? Encoding.UTF8;
      }

      Logger.Message($"[{FileName}] -> {args}");

      // Subscribe before starting, so a process that exits immediately cannot be missed.
      var process = new Process { StartInfo = info, EnableRaisingEvents = true };
      var exited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
      process.Exited += (_, _) => exited.TrySetResult(true);

      // .NET can raise Exited before the last redirected lines are delivered, so a run only counts as
      // finished once both streams sent their end-of-stream event (Data == null). Unlike the parameterless
      // WaitForExit(), awaiting these events honors the timeout, e.g. if a child process keeps the pipe open.
      var outputDrained = Task.CompletedTask;
      if (Options.WriteLog)
      {
        var stdOutClosed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var errOutClosed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        outputDrained = Task.WhenAll(stdOutClosed.Task, errOutClosed.Task);

        process.OutputDataReceived += (_, e) =>
        {
          if (e.Data is null)
            stdOutClosed.TrySetResult(true);
          else if (e.Data.Length != 0)
            Logger.StdOut(e.Data.Trim());
        };

        process.ErrorDataReceived += (_, e) =>
        {
          if (e.Data is null)
            errOutClosed.TrySetResult(true);
          else if (e.Data.Length != 0)
            Logger.ErrOut(e.Data.Trim());
        };
      }

      var completedRun = Task.WhenAll(exited.Task, outputDrained);

      try
      {
        if (!process.Start())
        {
          process.Dispose();
          return new CommandlineResult()
          {
            State = CommandlineState.Faulted,
            ExitCode = Faulted
          };
        }
      }
      catch
      {
        process.Dispose();
        throw;
      }

      // Read redirected output in every mode, otherwise a full pipe buffer blocks the child.
      if (Options.WriteLog)
      {
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
      }

      if (!Options.WaitForExit)
      {
        var res = new CommandlineResult() { State = CommandlineState.Running };
        _ = completedRun.ContinueWith(_ =>
        {
          res.ExitCode = process.ExitCode;
          res.State = CommandlineState.Finished;
          process.Dispose();
        }, TaskScheduler.Default);
        return res;
      }

      using (process)
      {
        using var timeout = new CancellationTokenSource();
        if (Options.Timeout is { } limit && limit.TotalMilliseconds <= int.MaxValue)
          timeout.CancelAfter(limit < TimeSpan.Zero ? TimeSpan.Zero : limit);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (stop.Token.Register(() => stopped.TrySetResult(true)))
        {
          var completed = await Task.WhenAny(completedRun, stopped.Task).ConfigureAwait(false);
          if (completed != completedRun)
          {
            Kill(process);
            Logger.Message($"[{FileName}] -> killed");
            return new CommandlineResult()
            {
              State = CommandlineState.Timeout,
              ExitCode = process.HasExited ? process.ExitCode : null
            };
          }
        }

        Logger.Message($"[{FileName}] -> Exitcode: {process.ExitCode}");
        return new CommandlineResult()
        {
          State = CommandlineState.Finished,
          ExitCode = process.ExitCode
        };
      }
    }

    private static void Kill(Process process)
    {
      try
      {
        if (!process.HasExited)
          process.Kill();
        process.WaitForExit(5000);
      }
      catch (InvalidOperationException)
      {
        // already exited
      }
      catch (Win32Exception)
      {
        // exiting or access denied, nothing more we can do
      }
    }

    /// <inheritdoc cref="RunAsync(CancellationToken)"/>
    public Task<CommandlineResult> RunAsync() => RunAsync(CancellationToken.None);

    /// <summary>
    /// Executes the given Commandline
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the running process</param>
    /// <returns>An result object for the running Commandline</returns>
    public async Task<CommandlineResult> RunAsync(CancellationToken cancellationToken)
    {
      try
      {
        return await RunInternAsync(cancellationToken);
      }
      catch (Exception e)
      {
        if (Options.WriteLog)
          Logger.Message($"[ERR {FileName}] -> {e.Message}");
        return new CommandlineResult()
        {
          ExitCode = Faulted,
          State = CommandlineState.Faulted
        };
      }
    }
  }
}
