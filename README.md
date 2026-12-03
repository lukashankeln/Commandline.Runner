# Commandline.Runner
Easy to use Package to help you start new Processes


# Examples

## Basic
This examples shows how to start a new Process for `filename` with the argument `--foo`

```csharp
var cmd = CommandlineFactory.Create("filename").AddArgument("--foo").Build();

var result = await cmd.RunAsync();
``` 
## Arguments
`AddArgument` adds a raw fragment: it is passed as-is, so whitespace splits it into several arguments and quoting is up to you.
`AddArguments` passes each value verbatim as exactly one argument, whatever whitespace, quotes or backslashes it contains.

```csharp
var cmd = CommandlineFactory.Create("git")
                            .AddArguments("commit", "-m", "message with \"quotes\" and spaces")
                            .Build();
```

## Environment variables
Variables are added on top of the inherited environment; `null` removes an inherited variable. Values are never logged.

```csharp
var cmd = CommandlineFactory.Create("git")
                            .AddArguments("fetch")
                            .WithEnvironmentVariable("GIT_TERMINAL_PROMPT", "0")
                            .WithEnvironmentVariable("LC_ALL", "C")
                            .Build();
```
