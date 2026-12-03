using System;
using Xunit;

namespace Hankeln.Commandline.Runner.Test
{
  public class CommandlineFactoryTest
  {
    [Fact]
    public void Should_Build_Basic_Commandline()
    {
      var cmd = CommandlineFactory.Create("test").Build();

      Assert.Multiple(() => Assert.NotNull(cmd),
                      () => Assert.Equal("test", cmd.FileName),
                      () => Assert.Empty(cmd.Arguments),
                      () => Assert.NotNull(cmd.Options),
                      () => Assert.Null(cmd.Options.Timeout),
                      () => Assert.False(cmd.Options.WaitForExit),
                      () => Assert.False(cmd.Options.WriteLog),
                      () => Assert.Null(cmd.Options.Encoding),
                      () => Assert.Empty(cmd.Options.Environment));
    }

    [Fact]
    public void Should_Build_Basic_Commandline_With_Methods()
    {
      var cmd = CommandlineFactory.Create("test")
                                  .WithTimeout(TimeSpan.FromHours(1))
                                  .Build();

      Assert.Multiple(() => Assert.NotNull(cmd),
                      () => Assert.Equal("test", cmd.FileName),
                      () => Assert.Empty(cmd.Arguments),
                      () => Assert.NotNull(cmd.Options),
                      () => Assert.NotNull(cmd.Options.Timeout),
                      () => Assert.True(cmd.Options.WaitForExit),
                      () => Assert.False(cmd.Options.WriteLog),
                      () => Assert.Null(cmd.Options.Encoding));
    }

    [Fact]
    public void Should_Build_Commandline_With_Arguments()
    {
      var cmd = CommandlineFactory.Create("test").AddArgument("--foo").Build();

      Assert.Multiple(() => Assert.NotNull(cmd),
                      () => Assert.Equal("test", cmd.FileName),
                      () => Assert.Single(cmd.Arguments),
                      () => Assert.NotNull(cmd.Options),
                      () => Assert.Null(cmd.Options.Timeout),
                      () => Assert.False(cmd.Options.WaitForExit),
                      () => Assert.False(cmd.Options.WriteLog),
                      () => Assert.Null(cmd.Options.Encoding));
    }

    [Fact]
    public void Should_Build_Commandline_With_Arguments_And_Options()
    {
      var cmd = CommandlineFactory.Create("test").AddArgument("--foo").Build(options =>
      {
        options.WaitForExit = true;
        options.WriteLog = true;
      });

      Assert.Multiple(() => Assert.NotNull(cmd),
                      () => Assert.Equal("test", cmd.FileName),
                      () => Assert.Single(cmd.Arguments),
                      () => Assert.NotNull(cmd.Options),
                      () => Assert.Null(cmd.Options.Timeout),
                      () => Assert.True(cmd.Options.WaitForExit),
                      () => Assert.True(cmd.Options.WriteLog),
                      () => Assert.Null(cmd.Options.Encoding));
    }

    [Fact]
    public void Should_Quote_Structured_Arguments()
    {
      var cmd = CommandlineFactory.Create("test")
                                  .AddArgument("--raw fragment")
                                  .AddArguments("plain", "with space", "")
                                  .Build();

      Assert.Equal(new[] { "--raw fragment", "plain", "\"with space\"", "\"\"" }, cmd.Arguments);
    }

    [Fact]
    public void Should_Set_Environment_Variables()
    {
      var cmd = CommandlineFactory.Create("test")
                                  .WithEnvironmentVariable("FOO", "bar")
                                  .WithEnvironmentVariable("REMOVED", null)
                                  .Build();

      Assert.Multiple(() => Assert.Equal(2, cmd.Options.Environment.Count),
                      () => Assert.Equal("bar", cmd.Options.Environment["FOO"]),
                      () => Assert.Null(cmd.Options.Environment["REMOVED"]));
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("", "\"\"")]
    [InlineData("with space", "\"with space\"")]
    [InlineData("tab\there", "\"tab\there\"")]
    [InlineData("quote\"inside", "\"quote\\\"inside\"")]
    [InlineData("back\\slash", "back\\slash")]
    [InlineData("trailing\\ space\\", "\"trailing\\ space\\\\\"")]
    [InlineData("back\\\"quote", "\"back\\\\\\\"quote\"")]
    public void Should_Escape_Argument(string argument, string expected)
    {
      Assert.Equal(expected, ArgumentEscaper.Escape(argument));
    }
  }
}
