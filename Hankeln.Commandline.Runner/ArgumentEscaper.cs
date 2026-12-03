using System.Text;

namespace Hankeln.Commandline.Runner
{
  /// <summary>
  /// Quotes a single argument so it survives being joined into <c>ProcessStartInfo.Arguments</c>.
  /// </summary>
  /// <remarks>
  /// Mirrors <c>PasteArguments.AppendArgument</c> from dotnet/runtime, which .NET itself uses to turn
  /// <c>ProcessStartInfo.ArgumentList</c> into a command line on Windows. On Unix .NET splits
  /// <c>ProcessStartInfo.Arguments</c> back into an argv with the inverse rules, so an escaped
  /// argument arrives verbatim on every platform (and works on netstandard2.0, which lacks ArgumentList).
  /// </remarks>
  internal static class ArgumentEscaper
  {
    private const char Quote = '"';
    private const char Backslash = '\\';

    public static string Escape(string argument)
    {
      if (argument.Length != 0 && ContainsNoWhitespaceOrQuotes(argument))
        return argument;

      var sb = new StringBuilder(argument.Length + 2);
      sb.Append(Quote);

      var idx = 0;
      while (idx < argument.Length)
      {
        var c = argument[idx++];
        if (c == Backslash)
        {
          var numBackslashes = 1;
          while (idx < argument.Length && argument[idx] == Backslash)
          {
            idx++;
            numBackslashes++;
          }

          if (idx == argument.Length)
          {
            // Backslashes before the closing quote must be doubled.
            sb.Append(Backslash, numBackslashes * 2);
          }
          else if (argument[idx] == Quote)
          {
            // Backslashes before a literal quote are doubled, plus one to escape the quote.
            sb.Append(Backslash, numBackslashes * 2 + 1);
            sb.Append(Quote);
            idx++;
          }
          else
          {
            // Backslashes not followed by a quote are literal.
            sb.Append(Backslash, numBackslashes);
          }

          continue;
        }

        if (c == Quote)
        {
          sb.Append(Backslash);
          sb.Append(Quote);
          continue;
        }

        sb.Append(c);
      }

      sb.Append(Quote);
      return sb.ToString();
    }

    private static bool ContainsNoWhitespaceOrQuotes(string s)
    {
      foreach (var c in s)
      {
        if (char.IsWhiteSpace(c) || c == Quote)
          return false;
      }

      return true;
    }
  }
}
