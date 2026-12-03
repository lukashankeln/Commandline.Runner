using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Hankeln.Commandline.Runner.Logging;
using Xunit;
using static Hankeln.Commandline.Runner.CommandlineResult;

namespace Hankeln.Commandline.Runner.Test
{
  /// <summary>
  /// Runs real processes. Uses POSIX tools (sh, printf, sleep), so the tests are no-ops on Windows.
  /// </summary>
  public class CommandlineExecutionTest
  {
    private static bool Unsupported => OperatingSystem.IsWindows();

    [Fact]
    public async Task Should_Pass_Structured_Arguments_Verbatim()
    {
      if (Unsupported) return;

      var logger = new StringBuilderCommandlineLogging();
      var result = await CommandlineFactory.Create("printf")
                                           .AddArguments("<%s>",
                                                         "plain",
                                                         "with space",
                                                         "",
                                                         "quote\"inside",
                                                         "trailing\\",
                                                         "back\\\"slash-quote",
                                                         "double\\\\\"",
                                                         "tab\there",
                                                         "'single'",
                                                         "$HOME")
                                           .WithLogger(logger)
                                           .WithTimeout(TimeSpan.FromSeconds(10))
                                           .Build()
                                           .RunAsync();

      Assert.True(result.Success);
      Assert.Equal("<plain><with space><><quote\"inside><trailing\\><back\\\"slash-quote><double\\\\\"><tab\there><'single'><$HOME>",
                   logger.StdOutBuilder.ToString().TrimEnd());
    }

    [Fact]
    public async Task Should_Keep_Raw_Arguments_And_Mix_With_Structured_Ones()
    {
      if (Unsupported) return;

      var logger = new StringBuilderCommandlineLogging();
      var result = await CommandlineFactory.Create("printf")
                                           .AddArgument("<%s>")
                                           .AddArgument("a b") // raw fragment: split by the OS like before
                                           .AddArguments("c d")
                                           .WithLogger(logger)
                                           .WithTimeout(TimeSpan.FromSeconds(10))
                                           .Build()
                                           .RunAsync();

      Assert.True(result.Success);
      Assert.Equal("<a><b><c d>", logger.StdOutBuilder.ToString().TrimEnd());
    }

    [Fact]
    public async Task Should_Deliver_All_Output_Printed_Right_Before_Exit()
    {
      if (Unsupported) return;

      const int lines = 10000;
      for (var run = 0; run < 25; run++)
      {
        var logger = new StringBuilderCommandlineLogging();
        var result = await CommandlineFactory.Create("sh")
                                             .AddArguments("-c", $"seq 1 {lines}; seq 1 {lines} >&2")
                                             .WithLogger(logger)
                                             .WithTimeout(TimeSpan.FromSeconds(30))
                                             .Build()
                                             .RunAsync();

        Assert.True(result.Success, $"run {run}: {result.State} {result.ExitCode}");
        AssertAllLines(logger.StdOutBuilder.ToString(), lines, $"run {run} stdout");
        AssertAllLines(logger.ErrOutBuilder.ToString(), lines, $"run {run} stderr");
      }
    }

    [Fact]
    public async Task Should_Deliver_All_Output_When_Not_Waiting()
    {
      if (Unsupported) return;

      const int lines = 10000;
      var logger = new StringBuilderCommandlineLogging();
      var result = await CommandlineFactory.Create("seq")
                                           .AddArguments("1", lines.ToString())
                                           .WithLogger(logger)
                                           .Build(o => o.WaitForExit = false)
                                           .RunAsync();

      var deadline = DateTime.UtcNow.AddSeconds(10);
      while (result.State == CommandlineState.Running && DateTime.UtcNow < deadline)
        await Task.Delay(20);

      Assert.Equal(CommandlineState.Finished, result.State);
      AssertAllLines(logger.StdOutBuilder.ToString(), lines, "stdout");
    }

    [Fact]
    public async Task Should_Respect_Timeout_When_A_Child_Keeps_The_Output_Open()
    {
      if (Unsupported) return;

      // The shell exits immediately, but the backgrounded sleep inherits stdout and keeps the pipe open.
      var sw = Stopwatch.StartNew();
      var result = await CommandlineFactory.Create("sh")
                                           .AddArguments("-c", "sleep 3 & echo started")
                                           .WithLogger(new StringBuilderCommandlineLogging())
                                           .WithTimeout(TimeSpan.FromMilliseconds(500))
                                           .Build()
                                           .RunAsync();

      Assert.Equal(CommandlineState.Timeout, result.State);
      Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"took {sw.Elapsed}");
    }

    private static void AssertAllLines(string output, int expected, string context)
    {
      var actual = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
      Assert.True(actual.Length == expected, $"{context}: expected {expected} lines, got {actual.Length}");
      Assert.Equal(expected.ToString(), actual[^1].Trim());
    }

    [Fact]
    public async Task Should_Set_And_Remove_Environment_Variables()
    {
      if (Unsupported) return;

      var logger = new StringBuilderCommandlineLogging();
      var result = await CommandlineFactory.Create("sh")
                                           .AddArguments("-c", "printf '<%s><%s>' \"$RUNNER_TEST_VAR\" \"${HOME-unset}\"")
                                           .WithEnvironmentVariable("RUNNER_TEST_VAR", "hello world")
                                           .WithEnvironmentVariable("HOME", null)
                                           .WithLogger(logger)
                                           .WithTimeout(TimeSpan.FromSeconds(10))
                                           .Build()
                                           .RunAsync();

      Assert.True(result.Success);
      Assert.Equal("<hello world><unset>", logger.StdOutBuilder.ToString().TrimEnd());
    }

    [Fact]
    public async Task Should_Return_Exit_Code()
    {
      if (Unsupported) return;

      var result = await CommandlineFactory.Create("sh")
                                           .AddArguments("-c", "exit 3")
                                           .WithTimeout(TimeSpan.FromSeconds(10))
                                           .Build()
                                           .RunAsync();

      Assert.Equal(CommandlineState.Finished, result.State);
      Assert.Equal(3, result.ExitCode);
      Assert.False(result.Success);
    }

    [Fact]
    public async Task Should_Not_Poll_When_Waiting_For_Exit()
    {
      if (Unsupported) return;

      var cmd = CommandlineFactory.Create("sh").AddArguments("-c", "exit 0").Build(o => o.WaitForExit = true);
      await cmd.RunAsync(); // warm-up

      const int runs = 10;
      var sw = Stopwatch.StartNew();
      for (var i = 0; i < runs; i++)
        Assert.True((await cmd.RunAsync()).Success);

      // The old polling loop needed >= 500ms per process; allow generous headroom for slow CI runners.
      Assert.True(sw.Elapsed < TimeSpan.FromMilliseconds(runs * 250), $"took {sw.Elapsed}");
    }

    [Fact]
    public async Task Should_Kill_On_Timeout()
    {
      if (Unsupported) return;

      var sw = Stopwatch.StartNew();
      var result = await CommandlineFactory.Create("sleep")
                                           .AddArguments("10")
                                           .WithTimeout(TimeSpan.FromMilliseconds(200))
                                           .Build()
                                           .RunAsync();

      Assert.Equal(CommandlineState.Timeout, result.State);
      Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"took {sw.Elapsed}");
    }

    [Fact]
    public async Task Should_Kill_On_Cancellation()
    {
      if (Unsupported) return;

      using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
      var sw = Stopwatch.StartNew();
      var result = await CommandlineFactory.Create("sleep")
                                           .AddArguments("10")
                                           .Build(o => o.WaitForExit = true)
                                           .RunAsync(cts.Token);

      Assert.Equal(CommandlineState.Timeout, result.State);
      Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"took {sw.Elapsed}");
    }

    [Fact]
    public async Task Should_Report_Finished_When_Not_Waiting()
    {
      if (Unsupported) return;

      var result = await CommandlineFactory.Create("sh")
                                           .AddArguments("-c", "sleep 0.2; exit 4")
                                           .Build()
                                           .RunAsync();

      Assert.Equal(CommandlineState.Running, result.State);

      var deadline = DateTime.UtcNow.AddSeconds(5);
      while (result.State == CommandlineState.Running && DateTime.UtcNow < deadline)
        await Task.Delay(20);

      Assert.Equal(CommandlineState.Finished, result.State);
      Assert.Equal(4, result.ExitCode);
    }

    [Fact]
    public async Task Should_Report_Faulted_For_Missing_Executable()
    {
      var result = await CommandlineFactory.Create("definitely-not-an-existing-binary-4711")
                                           .WithTimeout(TimeSpan.FromSeconds(10))
                                           .Build()
                                           .RunAsync();

      Assert.Equal(CommandlineState.Faulted, result.State);
      Assert.Equal(Faulted, result.ExitCode);
    }
  }
}
