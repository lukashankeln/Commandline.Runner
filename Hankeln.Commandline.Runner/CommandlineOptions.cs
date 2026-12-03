using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Hankeln.Commandline.Runner
{
  /// <summary> Defining Options to change the behavior of the <see cref="Commandline"/> </summary>
  public sealed class CommandlineOptions
  {
    /// <summary>
    /// If set the Commandline will wait for the Process to exit
    /// </summary>
    public bool WaitForExit { get; set; }

    /// <summary>
    /// If set the Std and Error out are logged
    /// </summary>
    public bool WriteLog { get; set; }

    /// <summary>
    /// If set and <seealso cref="WaitForExit"/> is set the started Process is killed after specified time
    /// </summary>
    public TimeSpan? Timeout { get; set; }

    /// <summary>
    /// Std-Out and Err-Out Encoding, if not set, defaults to UTF8
    /// </summary>
    public Encoding? Encoding { get; set; }

    /// <summary>
    /// The Working-Directory to be set for the Process
    /// </summary>
    public DirectoryInfo? WorkingDirectory { get; set; }

    /// <summary>
    /// Environment variables to set for the Process, on top of the inherited environment.
    /// A <![CDATA[null]]> value removes the variable from the inherited environment.
    /// </summary>
    /// <remarks>Values are never logged, so this is safe for secrets.</remarks>
    public IDictionary<string, string?> Environment { get; } = new Dictionary<string, string?>();
  }
}
